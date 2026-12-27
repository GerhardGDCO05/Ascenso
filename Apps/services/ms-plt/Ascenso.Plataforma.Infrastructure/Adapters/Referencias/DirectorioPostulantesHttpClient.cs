using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Ascenso.Plataforma.Application.Comunicaciones.Interfaces;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Infrastructure.Adapters.Seguridad;
using Microsoft.Extensions.Logging;

namespace Ascenso.Plataforma.Infrastructure.Adapters.Referencias;

/// <summary>
/// Consulta en <c>MS-POS</c> (<c>GET internal/v1/postulantes/{id}/usuario</c>) el usuario dueño de un expediente.
/// Un <c>404</c> significa que el expediente no existe; cualquier otro fallo se propaga como
/// <see cref="DependenciaNoDisponibleException"/> para que el bus reintente el hito.
/// </summary>
internal sealed partial class DirectorioPostulantesHttpClient : IDirectorioPostulantesClient
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly OpcionesReferenciasExternas _opciones;
    private readonly ProveedorServiceTokenPlataforma? _proveedorServiceToken;
    private readonly ILogger<DirectorioPostulantesHttpClient> _logger;

    public DirectorioPostulantesHttpClient(
        IHttpClientFactory httpClientFactory,
        OpcionesReferenciasExternas opciones,
        ProveedorServiceTokenPlataforma? proveedorServiceToken,
        ILogger<DirectorioPostulantesHttpClient> logger)
    {
        ArgumentNullException.ThrowIfNull(httpClientFactory);
        ArgumentNullException.ThrowIfNull(opciones);
        ArgumentNullException.ThrowIfNull(logger);

        _httpClientFactory = httpClientFactory;
        _opciones = opciones;
        _proveedorServiceToken = proveedorServiceToken;
        _logger = logger;
    }

    public async Task<Guid?> ObtenerUsuarioIdAsync(Guid postulanteId, CancellationToken ct = default)
    {
        if (postulanteId == Guid.Empty || !_opciones.Postulaciones.Habilitado)
        {
            return null;
        }

        var cliente = _httpClientFactory.CreateClient(VerificadorTitularidadReferenciaHttpClient.ClientePostulaciones);

        try
        {
            using var peticion = new HttpRequestMessage(HttpMethod.Get, $"internal/v1/postulantes/{postulanteId:D}/usuario");

            if (_opciones.Postulaciones.UsaServiceToken)
            {
                if (_proveedorServiceToken is null)
                {
                    throw new DependenciaNoDisponibleException("El proveedor de Service Token de Keycloak no está configurado.");
                }

                var token = await _proveedorServiceToken.ObtenerTokenAsync(ct);
                peticion.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            }

            using var respuesta = await cliente.SendAsync(peticion, ct);

            if (respuesta.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }

            if (respuesta.StatusCode == HttpStatusCode.Unauthorized)
            {
                _proveedorServiceToken?.Invalidar();
            }

            if (!respuesta.IsSuccessStatusCode)
            {
                LogEstadoInesperado(_logger, (int)respuesta.StatusCode, postulanteId);
                throw new DependenciaNoDisponibleException(
                    $"MS-POS respondió con HTTP {(int)respuesta.StatusCode} al resolver el usuario del postulante.");
            }

            var cuerpo = await respuesta.Content.ReadFromJsonAsync<RespuestaUsuarioPostulante>(cancellationToken: ct);
            return cuerpo is { UsuarioId: var usuarioId } && usuarioId != Guid.Empty ? usuarioId : null;
        }
        catch (DependenciaNoDisponibleException)
        {
            throw;
        }
        catch (OperationCanceledException ex) when (!ct.IsCancellationRequested)
        {
            LogFallo(_logger, postulanteId, ex);
            throw new DependenciaNoDisponibleException("MS-POS no respondió al resolver el usuario del postulante.");
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or NotSupportedException or ServicioReferenciasNoDisponibleException)
        {
            LogFallo(_logger, postulanteId, ex);
            throw new DependenciaNoDisponibleException("No fue posible resolver el usuario del postulante en MS-POS.");
        }
    }

    [LoggerMessage(
        EventId = 3293,
        Level = LogLevel.Warning,
        Message = "MS-POS respondió HTTP {Estado} al resolver el usuario del postulante {PostulanteId}.")]
    private static partial void LogEstadoInesperado(ILogger logger, int estado, Guid postulanteId);

    [LoggerMessage(
        EventId = 3294,
        Level = LogLevel.Warning,
        Message = "Falló la consulta a MS-POS del usuario del postulante {PostulanteId}.")]
    private static partial void LogFallo(ILogger logger, Guid postulanteId, Exception excepcion);

    private sealed class RespuestaUsuarioPostulante
    {
        [JsonPropertyName("usuarioId")]
        public Guid UsuarioId { get; init; }
    }
}
