using System.Globalization;
using System.Net;
using System.Text.Json;
using Ascenso.Becas.Application.Correlacion;
using Ascenso.Becas.Application.Excepciones;
using Ascenso.Becas.Application.Renovacion.Puertos;

namespace Ascenso.Becas.Infrastructure.Adapters.Clientes;

/// <summary>Consulta preliminar propuesta; la reserva atómica sigue siendo aparte.</summary>
public sealed class PresupuestoRenovacionProgramaClient : IPresupuestoRenovacionPrograma
{
    private readonly HttpClient _cliente;
    private readonly ICorrelacionContexto _correlacion;

    public PresupuestoRenovacionProgramaClient(HttpClient cliente,
        ICorrelacionContexto correlacion)
    {
        _cliente = cliente ?? throw new ArgumentNullException(nameof(cliente));
        _correlacion = correlacion ?? throw new ArgumentNullException(nameof(correlacion));
    }

    public async Task<bool?> TieneDisponibilidadAsync(Guid programaBecaId,
        Guid periodoSolicitadoId, decimal montoSolicitado, decimal? saldoAnterior = null,
        CancellationToken cancellationToken = default)
    {
        if (programaBecaId == Guid.Empty || periodoSolicitadoId == Guid.Empty
            || montoSolicitado <= 0m || saldoAnterior < 0m
            || decimal.Round(montoSolicitado, 2) != montoSolicitado)
            throw new ArgumentException("La consulta presupuestaria está incompleta.");

        var monto = montoSolicitado.ToString("0.00", CultureInfo.InvariantCulture);
        var continuidad = saldoAnterior is null ? string.Empty
            : "&saldoAnterior=" + saldoAnterior.Value.ToString("0.00", CultureInfo.InvariantCulture);
        using var solicitud = SolicitudIntegracion.Crear(HttpMethod.Get,
            $"internal/v1/programas/{programaBecaId}/periodos/{periodoSolicitadoId}/disponibilidad-renovacion?montoSolicitado={monto}{continuidad}",
            _correlacion);
        HttpResponseMessage respuesta;
        try
        {
            respuesta = await _cliente.SendAsync(solicitud,
                HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        }
        catch (HttpRequestException excepcion)
        {
            throw NoDisponible(excepcion);
        }
        catch (TaskCanceledException excepcion) when (!cancellationToken.IsCancellationRequested)
        {
            throw NoDisponible(excepcion);
        }

        using (respuesta)
        {
            if (respuesta.StatusCode == HttpStatusCode.NotFound)
                return null;
            if (respuesta.StatusCode != HttpStatusCode.OK)
                throw NoDisponible();

            RespuestaDisponibilidad? disponibilidad;
            try
            {
                var cuerpo = await SolicitudIntegracion.LeerCuerpoAsync(respuesta,
                    cancellationToken);
                disponibilidad = JsonSerializer.Deserialize<RespuestaDisponibilidad>(
                    cuerpo, SolicitudIntegracion.OpcionesJson);
            }
            catch (JsonException excepcion)
            {
                throw NoDisponible(excepcion);
            }
            catch (HttpRequestException excepcion)
            {
                throw NoDisponible(excepcion);
            }
            catch (TaskCanceledException excepcion) when (!cancellationToken.IsCancellationRequested)
            {
                throw NoDisponible(excepcion);
            }

            if (disponibilidad is null
                || disponibilidad.ProgramaBecaId != programaBecaId
                || disponibilidad.PeriodoAcademicoId != periodoSolicitadoId
                || disponibilidad.MontoSolicitado != montoSolicitado
                || disponibilidad.TieneDisponibilidad is null)
                throw NoDisponible();

            return disponibilidad.TieneDisponibilidad.Value;
        }
    }

    private static DependenciaNoDisponibleException NoDisponible(Exception? causa = null)
        => new("MS-PRG: disponibilidad de renovación", causa);

    private sealed record RespuestaDisponibilidad(Guid? ProgramaBecaId,
        Guid? PeriodoAcademicoId, decimal? MontoSolicitado,
        bool? TieneDisponibilidad);
}
