using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Ascenso.Plataforma.Application.Comunicaciones.Interfaces;
using Ascenso.Plataforma.Domain.Excepciones;
using Microsoft.Extensions.Logging;

namespace Ascenso.Plataforma.Infrastructure.Adapters.Keycloak;

/// <summary>
/// Resuelve en Keycloak (Admin REST API) el usuario de un postulante o becario: por el atributo
/// <c>postulante_id</c> o por su sujeto <c>sub</c>. Solo lee el identificador, el correo y si está habilitado.
/// Un fallo de red se propaga como <see cref="DependenciaNoDisponibleException"/> para que el bus reintente.
/// </summary>
internal sealed partial class ResolvedorUsuarioPostulanteKeycloakHttp : IResolvedorUsuarioPostulante
{
    private readonly HttpClient _httpClient;
    private readonly OpcionesKeycloakAdmin _opciones;
    private readonly ILogger<ResolvedorUsuarioPostulanteKeycloakHttp> _logger;

    public ResolvedorUsuarioPostulanteKeycloakHttp(
        HttpClient httpClient,
        OpcionesKeycloakAdmin opciones,
        ILogger<ResolvedorUsuarioPostulanteKeycloakHttp> logger)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        ArgumentNullException.ThrowIfNull(opciones);
        ArgumentNullException.ThrowIfNull(logger);

        _httpClient = httpClient;
        _opciones = opciones;
        _logger = logger;
    }

    public async Task<UsuarioPostulanteResuelto?> ResolverPorPostulanteIdAsync(
        Guid postulanteId,
        CancellationToken ct = default)
    {
        if (postulanteId == Guid.Empty)
        {
            return null;
        }

        var postulanteTexto = postulanteId.ToString("D");
        var query = Uri.EscapeDataString($"{SincronizadorUsuariosKeycloakHttp.AtributoPostulanteId}:{postulanteTexto}");
        var ruta = $"admin/realms/{Uri.EscapeDataString(_opciones.Realm)}/users?q={query}&exact=true&briefRepresentation=false";

        var candidatos = await ConsultarAsync<List<UsuarioKeycloak>>(ruta, "buscar usuario por postulante_id", ct) ?? [];

        var usuario = candidatos.FirstOrDefault(u =>
            u.Attributes is not null
            && u.Attributes.TryGetValue(SincronizadorUsuariosKeycloakHttp.AtributoPostulanteId, out var valores)
            && valores.Any(v => string.Equals(v?.Trim(), postulanteTexto, StringComparison.OrdinalIgnoreCase)));

        return Mapear(usuario);
    }

    public async Task<UsuarioPostulanteResuelto?> ResolverPorUsuarioIdAsync(
        Guid usuarioId,
        CancellationToken ct = default)
    {
        if (usuarioId == Guid.Empty)
        {
            return null;
        }

        var ruta = $"admin/realms/{Uri.EscapeDataString(_opciones.Realm)}/users/{usuarioId:D}";
        var usuario = await ConsultarAsync<UsuarioKeycloak>(ruta, "consultar usuario por sub", ct);
        return Mapear(usuario);
    }

    private async Task<T?> ConsultarAsync<T>(string ruta, string operacion, CancellationToken ct)
        where T : class
    {
        try
        {
            var token = await KeycloakAdminHttpHelper.ObtenerTokenAdminAsync(_httpClient, _opciones, ct);
            using var peticion = KeycloakAdminHttpHelper.CrearPeticion(HttpMethod.Get, ruta, token);
            using var respuesta = await _httpClient.SendAsync(peticion, ct);

            if (respuesta.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }

            KeycloakAdminHttpHelper.AsegurarRespuestaExitosa(respuesta, operacion);
            return await respuesta.Content.ReadFromJsonAsync<T>(cancellationToken: ct);
        }
        catch (DependenciaNoDisponibleException)
        {
            throw;
        }
        catch (OperationCanceledException ex) when (!ct.IsCancellationRequested)
        {
            LogFallo(_logger, operacion, ex);
            throw new DependenciaNoDisponibleException("Keycloak no respondió al resolver el destinatario de la notificación.");
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or NotSupportedException)
        {
            LogFallo(_logger, operacion, ex);
            throw new DependenciaNoDisponibleException("No fue posible resolver el destinatario de la notificación en Keycloak.");
        }
    }

    private static UsuarioPostulanteResuelto? Mapear(UsuarioKeycloak? usuario)
    {
        if (usuario is null || !Guid.TryParse(usuario.Id, out var id) || id == Guid.Empty)
        {
            return null;
        }

        return new UsuarioPostulanteResuelto(
            id,
            string.IsNullOrWhiteSpace(usuario.Email) ? null : usuario.Email.Trim(),
            usuario.Enabled ?? true);
    }

    [LoggerMessage(
        EventId = 3291,
        Level = LogLevel.Warning,
        Message = "Keycloak falló al {Operacion} para una notificación de postulante o becario.")]
    private static partial void LogFallo(ILogger logger, string operacion, Exception excepcion);

    private sealed class UsuarioKeycloak
    {
        [JsonPropertyName("id")]
        public string? Id { get; init; }

        [JsonPropertyName("email")]
        public string? Email { get; init; }

        [JsonPropertyName("enabled")]
        public bool? Enabled { get; init; }

        [JsonPropertyName("attributes")]
        public Dictionary<string, List<string?>>? Attributes { get; init; }
    }
}
