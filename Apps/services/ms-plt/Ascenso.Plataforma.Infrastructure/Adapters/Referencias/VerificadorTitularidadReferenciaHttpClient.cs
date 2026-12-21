using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Interfaces;
using Ascenso.Plataforma.Domain.Mensajeria.Enums;
using Ascenso.Plataforma.Infrastructure.Adapters.Seguridad;
using Microsoft.Extensions.Logging;

namespace Ascenso.Plataforma.Infrastructure.Adapters.Referencias;

/// <summary>
/// Verifica existencia y titularidad de postulaciones (<c>MS-POS</c>) y becas (<c>MS-BEC</c>)
/// con política fail-closed (<c>503</c>) cuando el servicio externo habilitado no responde o falla.
/// </summary>
internal sealed partial class VerificadorTitularidadReferenciaHttpClient : IVerificadorTitularidadReferenciaClient
{
    public const string ClientePostulaciones = "ReferenciasPostulaciones";
    public const string ClienteBecas = "ReferenciasBecas";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly OpcionesReferenciasExternas _opciones;
    private readonly ProveedorServiceTokenPlataforma? _proveedorServiceToken;
    private readonly ILogger<VerificadorTitularidadReferenciaHttpClient> _logger;

    public VerificadorTitularidadReferenciaHttpClient(
        IHttpClientFactory httpClientFactory,
        OpcionesReferenciasExternas opciones,
        ProveedorServiceTokenPlataforma? proveedorServiceToken,
        ILogger<VerificadorTitularidadReferenciaHttpClient> logger)
    {
        ArgumentNullException.ThrowIfNull(httpClientFactory);
        ArgumentNullException.ThrowIfNull(opciones);
        ArgumentNullException.ThrowIfNull(logger);

        _httpClientFactory = httpClientFactory;
        _opciones = opciones;
        _proveedorServiceToken = proveedorServiceToken;
        _logger = logger;
    }

    public async Task<ResultadoVerificacionTitularidad> VerificarTitularidadAsync(
        TipoReferenciaConsulta tipoReferencia,
        Guid referenciaId,
        Guid usuarioId,
        Guid? postulanteId,
        CancellationToken ct = default)
    {
        var opcionServicio = tipoReferencia switch
        {
            TipoReferenciaConsulta.Postulacion => _opciones.Postulaciones,
            TipoReferenciaConsulta.Beca => _opciones.Becas,
            _ => throw new MensajeConsultaInvalidoException("Tipo de referencia no válido.")
        };

        if (!opcionServicio.Habilitado)
        {
            return new ResultadoVerificacionTitularidad(Existe: true, EsTitular: true, ProgramaId: Guid.Empty);
        }

        var (nombreCliente, rutaBase) = tipoReferencia == TipoReferenciaConsulta.Postulacion
            ? (ClientePostulaciones, $"internal/v1/postulaciones/{referenciaId:D}/titularidad")
            : (ClienteBecas, $"internal/v1/becas/{referenciaId:D}/titularidad");

        var query = postulanteId.HasValue && postulanteId.Value != Guid.Empty
            ? $"?usuarioId={usuarioId:D}&postulanteId={postulanteId.Value:D}"
            : $"?usuarioId={usuarioId:D}";

        var cliente = _httpClientFactory.CreateClient(nombreCliente);

        try
        {
            using var peticion = new HttpRequestMessage(HttpMethod.Get, $"{rutaBase}{query}");

            if (opcionServicio.UsaServiceToken)
            {
                if (_proveedorServiceToken is null)
                {
                    throw new ServicioReferenciasNoDisponibleException(
                        "El proveedor de Service Token de Keycloak no está configurado.");
                }

                var token = await _proveedorServiceToken.ObtenerTokenAsync(ct);
                peticion.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            }

            using var respuesta = await cliente.SendAsync(peticion, ct);

            if (respuesta.StatusCode == HttpStatusCode.Unauthorized && opcionServicio.UsaServiceToken)
            {
                _proveedorServiceToken?.Invalidar();
                LogEstadoInesperado(_logger, nombreCliente, (int)respuesta.StatusCode, referenciaId);
                throw new ServicioReferenciasNoDisponibleException(
                    "El servicio de referencias rechazó el Service Token (HTTP 401).");
            }

            if (respuesta.StatusCode == HttpStatusCode.NotFound)
            {
                return new ResultadoVerificacionTitularidad(Existe: false, EsTitular: false, ProgramaId: Guid.Empty);
            }

            if (respuesta.StatusCode == HttpStatusCode.Forbidden)
            {
                return new ResultadoVerificacionTitularidad(Existe: true, EsTitular: false, ProgramaId: Guid.Empty);
            }

            if (!respuesta.IsSuccessStatusCode)
            {
                LogEstadoInesperado(_logger, nombreCliente, (int)respuesta.StatusCode, referenciaId);
                throw new ServicioReferenciasNoDisponibleException(
                    $"El servicio de referencias respondió con HTTP {(int)respuesta.StatusCode}.");
            }

            var cuerpo = await respuesta.Content.ReadFromJsonAsync<RespuestaTitularidadDto>(cancellationToken: ct);
            if (cuerpo is null)
            {
                LogRespuestaInvalida(_logger, nombreCliente, referenciaId);
                throw new ServicioReferenciasNoDisponibleException(
                    "El servicio de referencias devolvió una respuesta vacía o inválida.");
            }

            return new ResultadoVerificacionTitularidad(
                cuerpo.Existe,
                cuerpo.EsTitular,
                cuerpo.ProgramaId);
        }
        catch (ServicioReferenciasNoDisponibleException)
        {
            throw;
        }
        catch (OperationCanceledException ex) when (!ct.IsCancellationRequested)
        {
            LogTimeout(_logger, nombreCliente, referenciaId, ex);
            throw new ServicioReferenciasNoDisponibleException(
                "Tiempo de espera agotado al verificar la titularidad del expediente.");
        }
        catch (HttpRequestException ex)
        {
            LogErrorHttp(_logger, nombreCliente, referenciaId, ex);
            throw new ServicioReferenciasNoDisponibleException(
                "No fue posible comunicarse con el servicio dueño del expediente.");
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            LogErrorJson(_logger, nombreCliente, referenciaId, ex);
            throw new ServicioReferenciasNoDisponibleException(
                "La respuesta del servicio dueño del expediente no tiene un formato válido.");
        }
    }

    private sealed record RespuestaTitularidadDto(
        [property: JsonPropertyName("existe")] bool Existe,
        [property: JsonPropertyName("esTitular")] bool EsTitular,
        [property: JsonPropertyName("programaId")] Guid ProgramaId);

    [LoggerMessage(
        EventId = 3201,
        Level = LogLevel.Error,
        Message = "Respuesta HTTP inesperada ({StatusCode}) de {Cliente} al verificar titularidad de {ReferenciaId}.")]
    private static partial void LogEstadoInesperado(ILogger logger, string cliente, int statusCode, Guid referenciaId);

    [LoggerMessage(
        EventId = 3202,
        Level = LogLevel.Error,
        Message = "Respuesta vacía o inválida de {Cliente} al verificar titularidad de {ReferenciaId}.")]
    private static partial void LogRespuestaInvalida(ILogger logger, string cliente, Guid referenciaId);

    [LoggerMessage(
        EventId = 3203,
        Level = LogLevel.Error,
        Message = "Tiempo de espera agotado en {Cliente} al verificar titularidad de {ReferenciaId}.")]
    private static partial void LogTimeout(ILogger logger, string cliente, Guid referenciaId, Exception excepcion);

    [LoggerMessage(
        EventId = 3204,
        Level = LogLevel.Error,
        Message = "Error HTTP en {Cliente} al verificar titularidad de {ReferenciaId}.")]
    private static partial void LogErrorHttp(ILogger logger, string cliente, Guid referenciaId, Exception excepcion);

    [LoggerMessage(
        EventId = 3205,
        Level = LogLevel.Error,
        Message = "Error de deserialización JSON en {Cliente} al verificar titularidad de {ReferenciaId}.")]
    private static partial void LogErrorJson(ILogger logger, string cliente, Guid referenciaId, Exception excepcion);
}
