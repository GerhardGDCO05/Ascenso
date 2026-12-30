using System.Net;
using System.Text.Json;
using Ascenso.Becas.Application.Correlacion;
using Ascenso.Becas.Application.Excepciones;
using Ascenso.Becas.Application.Otorgamiento.Puertos;

namespace Ascenso.Becas.Infrastructure.Adapters.Clientes;

/// <summary>
/// Adaptador de MS-PRG para movimientos contables. El contrato permanece
/// deshabilitado hasta que el entorno integrado confirme explícitamente la
/// bandera correspondiente.
/// </summary>
public sealed class MovimientosPresupuestoProgramaClient : IMovimientoPresupuestoPrograma
{
    private const string EncabezadoIdempotencia = "Idempotency-Key";
    private readonly HttpClient _cliente;
    private readonly ICorrelacionContexto _correlacion;
    private readonly bool _contratoConfirmado;

    public MovimientosPresupuestoProgramaClient(HttpClient cliente,
        ICorrelacionContexto correlacion, bool contratoConfirmado)
    {
        _cliente = cliente ?? throw new ArgumentNullException(nameof(cliente));
        _correlacion = correlacion ?? throw new ArgumentNullException(nameof(correlacion));
        _contratoConfirmado = contratoConfirmado;
    }

    public Task AsegurarDisponibleAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!_contratoConfirmado)
            throw new DependenciaNoDisponibleException("MS-PRG: contrato de movimientos-presupuesto");

        // Solo comprueba que el contrato fue habilitado; no prueba salud remota.
        // RegistrarAsync realiza la operación y falla cerrado ante cualquier duda.
        return Task.CompletedTask;
    }

    public async Task RegistrarAsync(MovimientoPresupuestoPrograma movimiento,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(movimiento);
        await AsegurarDisponibleAsync(cancellationToken);
        ValidarMovimiento(movimiento);

        using var peticion = SolicitudIntegracion.Crear(HttpMethod.Post,
            $"internal/v1/programas/{movimiento.ProgramaBecaId}/movimientos-presupuesto",
            _correlacion);
        peticion.Headers.TryAddWithoutValidation(EncabezadoIdempotencia,
            movimiento.ClaveIdempotencia);
        var datos = new Dictionary<string, object>
        {
            ["becaId"] = movimiento.BecaId,
            ["periodoAcademicoId"] = movimiento.PeriodoAcademicoId,
            ["referenciaId"] = movimiento.ReferenciaId,
            ["tipoMovimiento"] = Codigo(movimiento.Tipo),
            ["monto"] = movimiento.Monto
        };
        if (movimiento.ReservaId is Guid reservaId)
            datos["reservaId"] = reservaId;
        peticion.Content = SolicitudIntegracion.ContenidoJson(datos);

        HttpResponseMessage respuesta;
        try
        {
            respuesta = await _cliente.SendAsync(peticion,
                HttpCompletionOption.ResponseContentRead, cancellationToken);
        }
        catch (HttpRequestException excepcion)
        {
            throw new DependenciaNoDisponibleException("MS-PRG", excepcion);
        }
        catch (TaskCanceledException excepcion) when (!cancellationToken.IsCancellationRequested)
        {
            throw new DependenciaNoDisponibleException("MS-PRG", excepcion);
        }

        using (respuesta)
        {
            if (respuesta.StatusCode != HttpStatusCode.OK)
                throw new DependenciaNoDisponibleException("MS-PRG",
                    new HttpRequestException(
                        $"MS-PRG no confirmó el movimiento: {(int)respuesta.StatusCode}.",
                        null, respuesta.StatusCode));

            string cuerpo;
            try
            {
                cuerpo = await SolicitudIntegracion.LeerCuerpoAsync(respuesta,
                    cancellationToken);
            }
            catch (HttpRequestException excepcion)
            {
                throw new DependenciaNoDisponibleException("MS-PRG", excepcion);
            }
            catch (TaskCanceledException excepcion) when (!cancellationToken.IsCancellationRequested)
            {
                throw new DependenciaNoDisponibleException("MS-PRG", excepcion);
            }

            AcuseMovimiento? acuse;
            try
            {
                acuse = JsonSerializer.Deserialize<AcuseMovimiento>(cuerpo,
                    SolicitudIntegracion.OpcionesJson);
            }
            catch (JsonException excepcion)
            {
                throw new DependenciaNoDisponibleException("MS-PRG", excepcion);
            }

            if (acuse is null || acuse.MovimientoId is null
                || acuse.MovimientoId == Guid.Empty
                || acuse.ClaveIdempotencia != movimiento.ClaveIdempotencia
                || acuse.ReferenciaId != movimiento.ReferenciaId
                || acuse.ReservaId != movimiento.ReservaId
                || !string.Equals(acuse.Estado, "REGISTRADO", StringComparison.Ordinal)
                || !string.Equals(acuse.HuellaPayload,
                    HuellaMovimientoPresupuesto.Calcular(movimiento),
                    StringComparison.Ordinal))
            {
                throw new DependenciaNoDisponibleException("MS-PRG",
                    new InvalidOperationException("MS-PRG no confirmó el movimiento solicitado."));
            }
        }
    }

    public async Task<ResultadoMovimientoPresupuesto?> ConsultarAsync(Guid programaBecaId,
        string claveIdempotencia, CancellationToken cancellationToken = default)
    {
        await AsegurarDisponibleAsync(cancellationToken);
        if (programaBecaId == Guid.Empty)
            throw new ArgumentException("El programa es obligatorio.", nameof(programaBecaId));
        ArgumentException.ThrowIfNullOrWhiteSpace(claveIdempotencia);

        using var peticion = SolicitudIntegracion.Crear(HttpMethod.Get,
            $"internal/v1/programas/{programaBecaId}/movimientos-presupuesto/por-clave/"
            + Uri.EscapeDataString(claveIdempotencia), _correlacion);
        peticion.Headers.TryAddWithoutValidation(EncabezadoIdempotencia, claveIdempotencia);
        HttpResponseMessage respuesta;
        try
        {
            respuesta = await _cliente.SendAsync(peticion,
                HttpCompletionOption.ResponseContentRead, cancellationToken);
        }
        catch (HttpRequestException excepcion)
        {
            throw new DependenciaNoDisponibleException("MS-PRG", excepcion);
        }
        catch (TaskCanceledException excepcion) when (!cancellationToken.IsCancellationRequested)
        {
            throw new DependenciaNoDisponibleException("MS-PRG", excepcion);
        }

        using (respuesta)
        {
            if (respuesta.StatusCode == HttpStatusCode.NotFound)
                return null;
            if (respuesta.StatusCode != HttpStatusCode.OK)
                throw new DependenciaNoDisponibleException("MS-PRG",
                    new HttpRequestException($"MS-PRG no pudo conciliar el movimiento: {(int)respuesta.StatusCode}.",
                        null, respuesta.StatusCode));
            var cuerpo = await SolicitudIntegracion.LeerCuerpoAsync(respuesta, cancellationToken);
            AcuseMovimiento? acuse;
            try
            {
                acuse = JsonSerializer.Deserialize<AcuseMovimiento>(cuerpo,
                    SolicitudIntegracion.OpcionesJson);
            }
            catch (JsonException excepcion)
            {
                throw new DependenciaNoDisponibleException("MS-PRG", excepcion);
            }
            if (acuse?.MovimientoId is not { } movimientoId || movimientoId == Guid.Empty
                || acuse.ReferenciaId is not { } referenciaId || referenciaId == Guid.Empty
                || !string.Equals(acuse.ClaveIdempotencia, claveIdempotencia, StringComparison.Ordinal)
                || !string.Equals(acuse.Estado, "REGISTRADO", StringComparison.Ordinal)
                || !EsHuellaSha256(acuse.HuellaPayload))
                throw new DependenciaNoDisponibleException("MS-PRG",
                    new InvalidOperationException("MS-PRG devolvió un acuse de conciliación inconsistente."));
            return new ResultadoMovimientoPresupuesto(movimientoId, referenciaId,
                acuse.ClaveIdempotencia!, acuse.Estado!, acuse.HuellaPayload, acuse.ReservaId);
        }
    }

    private static void ValidarMovimiento(MovimientoPresupuestoPrograma movimiento)
    {
        if (movimiento.ProgramaBecaId == Guid.Empty || movimiento.BecaId == Guid.Empty
            || movimiento.PeriodoAcademicoId == Guid.Empty || movimiento.ReferenciaId == Guid.Empty
            || movimiento.ReservaId == Guid.Empty
            || movimiento.ReservaId.HasValue && (movimiento.Tipo != TipoMovimientoPresupuestoPrograma.Revocacion
                || movimiento.ReferenciaId == movimiento.BecaId)
            || movimiento.Monto < 0m
            || movimiento.Tipo == TipoMovimientoPresupuestoPrograma.DesembolsoConfirmado
                && movimiento.Monto == 0m
            || string.IsNullOrWhiteSpace(movimiento.ClaveIdempotencia)
            || movimiento.ClaveIdempotencia.Length > 200
            || movimiento.ClaveIdempotencia.Any(char.IsControl))
            throw new ArgumentException("El movimiento contable está incompleto.", nameof(movimiento));

        _ = Codigo(movimiento.Tipo);
    }

    private static string Codigo(TipoMovimientoPresupuestoPrograma tipo)
        => tipo switch
        {
            TipoMovimientoPresupuestoPrograma.DesembolsoConfirmado => "DESEMBOLSO_CONFIRMADO",
            TipoMovimientoPresupuestoPrograma.Suspension => "SUSPENSION",
            TipoMovimientoPresupuestoPrograma.Reanudacion => "REANUDACION",
            TipoMovimientoPresupuestoPrograma.Revocacion => "REVOCACION",
            _ => throw new ArgumentOutOfRangeException(nameof(tipo), tipo,
                "El tipo de movimiento contable no es válido.")
        };

    private static bool EsHuellaSha256(string? huella)
        => huella is { Length: 64 }
            && huella.All(caracter => char.IsAsciiHexDigit(caracter));

    private sealed record AcuseMovimiento(Guid? MovimientoId,
        Guid? ReferenciaId, string? ClaveIdempotencia, string? Estado,
        string? HuellaPayload = null, Guid? ReservaId = null);
}
