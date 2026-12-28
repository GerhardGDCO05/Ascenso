using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Ascenso.Plataforma.Application.Comunicaciones.Interfaces;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Infrastructure.Adapters.Seguridad;
using Microsoft.Extensions.Logging;

namespace Ascenso.Plataforma.Infrastructure.Adapters.Programas;

/// <summary>
/// Lee de <c>MS-PRG</c> la fecha límite del reporte académico
/// (<c>GET /internal/v1/programas/{id}/periodos/{periodo}/calendario-academico</c>) y el cierre de la ventana
/// de renovación (<c>GET /internal/v1/programas/{id}/periodos/{periodo}/siguiente</c>) para RF-30.
/// Es tolerante: ante 404, error o tiempo agotado devuelve <see langword="null"/> y no se crea el plazo.
/// </summary>
internal sealed partial class CalendarioProgramaHttpClient : ICalendarioProgramaClient
{
    private readonly HttpClient _httpClient;
    private readonly OpcionesProgramasExternos _opciones;
    private readonly ProveedorServiceTokenPlataforma? _proveedorServiceToken;
    private readonly ILogger<CalendarioProgramaHttpClient> _logger;

    public CalendarioProgramaHttpClient(
        HttpClient httpClient,
        OpcionesProgramasExternos opciones,
        ProveedorServiceTokenPlataforma? proveedorServiceToken,
        ILogger<CalendarioProgramaHttpClient> logger)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        ArgumentNullException.ThrowIfNull(opciones);
        ArgumentNullException.ThrowIfNull(logger);

        _httpClient = httpClient;
        _opciones = opciones;
        _proveedorServiceToken = proveedorServiceToken;
        _logger = logger;
    }

    public async Task<DateOnly?> ObtenerFechaLimiteReporteAcademicoAsync(
        Guid programaBecaId,
        Guid periodoAcademicoId,
        CancellationToken ct = default)
    {
        var calendario = await ConsultarAsync<CalendarioAcademicoRespuesta>(
            $"internal/v1/programas/{programaBecaId:D}/periodos/{periodoAcademicoId:D}/calendario-academico",
            ct);

        return calendario is { Activo: true } && calendario.FechaLimiteReporteAcademico != default
            ? calendario.FechaLimiteReporteAcademico
            : null;
    }

    public async Task<DateOnly?> ObtenerFinVentanaRenovacionAsync(
        Guid programaBecaId,
        Guid periodoOrigenId,
        CancellationToken ct = default)
    {
        var siguiente = await ConsultarAsync<PeriodoSiguienteRespuesta>(
            $"internal/v1/programas/{programaBecaId:D}/periodos/{periodoOrigenId:D}/siguiente",
            ct);

        return siguiente?.Ventana is { Activo: true } ventana && ventana.VentanaRenovacionFin != default
            ? ventana.VentanaRenovacionFin
            : null;
    }

    private async Task<T?> ConsultarAsync<T>(string ruta, CancellationToken ct)
        where T : class
    {
        try
        {
            using var peticion = new HttpRequestMessage(HttpMethod.Get, ruta);

            if (_opciones.UsaServiceToken)
            {
                if (_proveedorServiceToken is null)
                {
                    return null;
                }

                var token = await _proveedorServiceToken.ObtenerTokenAsync(ct);
                peticion.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            }

            using var respuesta = await _httpClient.SendAsync(peticion, ct);

            if (respuesta.StatusCode == HttpStatusCode.Unauthorized)
            {
                _proveedorServiceToken?.Invalidar();
            }

            if (!respuesta.IsSuccessStatusCode)
            {
                if (respuesta.StatusCode != HttpStatusCode.NotFound)
                {
                    LogEstadoInesperado(_logger, ruta, (int)respuesta.StatusCode);
                }

                return null;
            }

            return await respuesta.Content.ReadFromJsonAsync<T>(cancellationToken: ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is OperationCanceledException or HttpRequestException or JsonException or NotSupportedException)
        {
            LogFallo(_logger, ruta, ex);
            return null;
        }
        catch (DependenciaNoDisponibleException ex)
        {
            LogFallo(_logger, ruta, ex);
            return null;
        }
    }

    [LoggerMessage(
        EventId = 3751,
        Level = LogLevel.Warning,
        Message = "MS-PRG respondió HTTP {Estado} al consultar {Ruta}; no se registrará el plazo de RF-30.")]
    private static partial void LogEstadoInesperado(ILogger logger, string ruta, int estado);

    [LoggerMessage(
        EventId = 3752,
        Level = LogLevel.Warning,
        Message = "No fue posible consultar {Ruta} en MS-PRG; no se registrará el plazo de RF-30.")]
    private static partial void LogFallo(ILogger logger, string ruta, Exception excepcion);

    private sealed record CalendarioAcademicoRespuesta(
        [property: JsonPropertyName("fechaLimiteReporteAcademico")] DateOnly FechaLimiteReporteAcademico,
        [property: JsonPropertyName("activo")] bool Activo);

    private sealed record VentanaRenovacionRespuesta(
        [property: JsonPropertyName("ventanaRenovacionFin")] DateOnly VentanaRenovacionFin,
        [property: JsonPropertyName("activo")] bool Activo);

    private sealed record PeriodoSiguienteRespuesta(
        [property: JsonPropertyName("ventana")] VentanaRenovacionRespuesta? Ventana);
}
