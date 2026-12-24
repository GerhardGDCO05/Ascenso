using System.Net;
using System.Text.Json;
using Ascenso.Becas.Application.Correlacion;
using Ascenso.Becas.Application.Excepciones;
using Ascenso.Becas.Application.Renovacion.Puertos;

namespace Ascenso.Becas.Infrastructure.Adapters.Clientes;

/// <summary>Consulta la ventana del periodo solicitado, aún sujeta a acuerdo con MS-PRG.</summary>
public sealed class VentanaRenovacionProgramaClient : IVentanaRenovacionPrograma
{
    private readonly HttpClient _cliente;
    private readonly ICorrelacionContexto _correlacion;

    public VentanaRenovacionProgramaClient(HttpClient cliente, ICorrelacionContexto correlacion)
    {
        _cliente = cliente ?? throw new ArgumentNullException(nameof(cliente));
        _correlacion = correlacion ?? throw new ArgumentNullException(nameof(correlacion));
    }

    public async Task<VentanaRenovacionPrograma?> ObtenerAsync(Guid programaBecaId,
        Guid periodoSolicitadoId, CancellationToken cancellationToken = default)
    {
        if (programaBecaId == Guid.Empty || periodoSolicitadoId == Guid.Empty)
            throw new ArgumentException("El programa y el periodo son obligatorios.");

        var ventana = await ConsultaRenovacionPrograma.ObtenerAsync<RespuestaVentana>(
            _cliente, _correlacion,
            $"internal/v1/programas/{programaBecaId}/periodos/{periodoSolicitadoId}/renovacion",
            cancellationToken);

        if (ventana is null)
            return null;
        if (ventana.ProgramaBecaId != programaBecaId
            || ventana.PeriodoAcademicoId != periodoSolicitadoId)
            throw ConsultaRenovacionPrograma.RespuestaInvalida();

        return ConsultaRenovacionPrograma.ValidarVentana(ventana);
    }

    private sealed record RespuestaVentana(Guid? ProgramaBecaId,
        Guid? PeriodoAcademicoId, DateOnly? VentanaRenovacionInicio,
        DateOnly? VentanaRenovacionFin, bool? Activo,
        bool? PermiteRenovacionTardiaExcepcional) : ConsultaRenovacionPrograma.IVentanaRespuesta;
}

/// <summary>Resuelve el siguiente periodo desde MS-PRG, sin inferirlo localmente.</summary>
public sealed class PeriodoSiguienteRenovacionProgramaClient : IPeriodoSiguienteRenovacionPrograma
{
    private readonly HttpClient _cliente;
    private readonly ICorrelacionContexto _correlacion;

    public PeriodoSiguienteRenovacionProgramaClient(HttpClient cliente,
        ICorrelacionContexto correlacion)
    {
        _cliente = cliente ?? throw new ArgumentNullException(nameof(cliente));
        _correlacion = correlacion ?? throw new ArgumentNullException(nameof(correlacion));
    }

    public async Task<PeriodoSiguienteRenovacionPrograma?> ObtenerAsync(
        Guid programaBecaId, Guid periodoOrigenId,
        CancellationToken cancellationToken = default)
    {
        if (programaBecaId == Guid.Empty || periodoOrigenId == Guid.Empty)
            throw new ArgumentException("El programa y el periodo son obligatorios.");

        var siguiente = await ConsultaRenovacionPrograma.ObtenerAsync<RespuestaSiguiente>(
            _cliente, _correlacion,
            $"internal/v1/programas/{programaBecaId}/periodos/{periodoOrigenId}/siguiente",
            cancellationToken);

        if (siguiente is null)
            return null;
        if (siguiente.ProgramaBecaId != programaBecaId
            || siguiente.PeriodoOrigenId != periodoOrigenId
            || siguiente.PeriodoSiguienteId is null
            || siguiente.PeriodoSiguienteId == Guid.Empty
            || siguiente.PeriodoSiguienteId == periodoOrigenId
            || siguiente.Ventana is null
            || siguiente.Ventana.PeriodoAcademicoId != siguiente.PeriodoSiguienteId)
            throw ConsultaRenovacionPrograma.RespuestaInvalida();

        var ventana = ConsultaRenovacionPrograma.ValidarVentana(siguiente.Ventana);
        return new PeriodoSiguienteRenovacionPrograma(programaBecaId,
            periodoOrigenId, siguiente.PeriodoSiguienteId.Value, ventana);
    }

    private sealed record RespuestaSiguiente(Guid? ProgramaBecaId,
        Guid? PeriodoOrigenId, Guid? PeriodoSiguienteId,
        RespuestaVentana? Ventana);

    private sealed record RespuestaVentana(Guid? PeriodoAcademicoId,
        DateOnly? VentanaRenovacionInicio, DateOnly? VentanaRenovacionFin,
        bool? Activo, bool? PermiteRenovacionTardiaExcepcional)
        : ConsultaRenovacionPrograma.IVentanaRespuesta;
}

internal static class ConsultaRenovacionPrograma
{
    internal interface IVentanaRespuesta
    {
        DateOnly? VentanaRenovacionInicio { get; }
        DateOnly? VentanaRenovacionFin { get; }
        bool? Activo { get; }
        bool? PermiteRenovacionTardiaExcepcional { get; }
    }

    internal static VentanaRenovacionPrograma ValidarVentana(IVentanaRespuesta ventana)
    {
        if (ventana.VentanaRenovacionInicio is null
            || ventana.VentanaRenovacionInicio == default(DateOnly)
            || ventana.VentanaRenovacionFin is null
            || ventana.VentanaRenovacionFin < ventana.VentanaRenovacionInicio
            || ventana.Activo is null
            || ventana.PermiteRenovacionTardiaExcepcional is null)
            throw RespuestaInvalida();

        return new VentanaRenovacionPrograma(
            ventana.VentanaRenovacionInicio.Value,
            ventana.VentanaRenovacionFin.Value,
            ventana.Activo.Value,
            ventana.PermiteRenovacionTardiaExcepcional.Value);
    }

    internal static async Task<T?> ObtenerAsync<T>(HttpClient cliente,
        ICorrelacionContexto correlacion, string ruta,
        CancellationToken cancellationToken)
    {
        using var solicitud = SolicitudIntegracion.Crear(HttpMethod.Get, ruta, correlacion);
        HttpResponseMessage respuesta;
        try
        {
            respuesta = await cliente.SendAsync(solicitud,
                HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        }
        catch (HttpRequestException excepcion)
        {
            throw RespuestaInvalida(excepcion);
        }
        catch (TaskCanceledException excepcion) when (!cancellationToken.IsCancellationRequested)
        {
            throw RespuestaInvalida(excepcion);
        }

        using (respuesta)
        {
            if (respuesta.StatusCode == HttpStatusCode.NotFound)
                return default;
            if (respuesta.StatusCode != HttpStatusCode.OK)
                throw RespuestaInvalida();

            try
            {
                var cuerpo = await SolicitudIntegracion.LeerCuerpoAsync(respuesta,
                    cancellationToken);
                return JsonSerializer.Deserialize<T>(cuerpo,
                    SolicitudIntegracion.OpcionesJson)
                    ?? throw RespuestaInvalida();
            }
            catch (JsonException excepcion)
            {
                throw RespuestaInvalida(excepcion);
            }
            catch (HttpRequestException excepcion)
            {
                throw RespuestaInvalida(excepcion);
            }
            catch (TaskCanceledException excepcion) when (!cancellationToken.IsCancellationRequested)
            {
                throw RespuestaInvalida(excepcion);
            }
        }
    }

    internal static DependenciaNoDisponibleException RespuestaInvalida(Exception? causa = null)
        => new("MS-PRG: calendario de renovación", causa);
}
