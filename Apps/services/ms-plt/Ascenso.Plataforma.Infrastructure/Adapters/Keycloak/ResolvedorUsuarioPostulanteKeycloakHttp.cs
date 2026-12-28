using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Ascenso.Plataforma.Application.Comunicaciones.Interfaces;
using Ascenso.Plataforma.Domain.Excepciones;
using Microsoft.Extensions.Logging;

namespace Ascenso.Plataforma.Infrastructure.Adapters.Keycloak;

/// <summary>
/// Resuelve en Keycloak (Admin REST API) el usuario de un postulante o becario: por el atributo
/// <c>postulante_id</c> o por su sujeto <c>sub</c>. Solo lee el identificador, el correo y si está habilitado.
/// También registra el atributo <c>postulante_id</c> cuando aún no existe (RF-29 / RF-30).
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

    public async Task<ResultadoVinculacionPostulante> VincularPostulanteIdAsync(
        Guid usuarioId,
        Guid postulanteId,
        CancellationToken ct = default)
    {
        if (usuarioId == Guid.Empty || postulanteId == Guid.Empty)
        {
            throw new ArgumentException("El usuario y el postulante son obligatorios para vincularlos.");
        }

        const string operacion = "registrar postulante_id en el usuario";
        var postulanteTexto = postulanteId.ToString("D");
        var ruta = $"admin/realms/{Uri.EscapeDataString(_opciones.Realm)}/users/{usuarioId:D}";

        try
        {
            var token = await KeycloakAdminHttpHelper.ObtenerTokenAdminAsync(_httpClient, _opciones, ct);

            using var consulta = KeycloakAdminHttpHelper.CrearPeticion(HttpMethod.Get, ruta, token);
            using var respuestaConsulta = await _httpClient.SendAsync(consulta, ct);
            if (respuestaConsulta.StatusCode == HttpStatusCode.NotFound)
            {
                return ResultadoVinculacionPostulante.UsuarioNoEncontrado;
            }

            KeycloakAdminHttpHelper.AsegurarRespuestaExitosa(respuestaConsulta, operacion);

            // Se reenvía la representación completa para no borrar correo, nombre ni otros atributos.
            var usuario = await respuestaConsulta.Content.ReadFromJsonAsync<JsonObject>(cancellationToken: ct)
                ?? throw new JsonException("Keycloak devolvió un usuario vacío.");

            if (usuario["attributes"] is not JsonObject atributos)
            {
                atributos = [];
                usuario["attributes"] = atributos;
            }

            var actuales = atributos[SincronizadorUsuariosKeycloakHttp.AtributoPostulanteId] is JsonArray valores
                ? valores.Select(v => v?.GetValue<string>()?.Trim()).Where(v => !string.IsNullOrEmpty(v)).ToArray()
                : [];

            if (actuales.Any(v => string.Equals(v, postulanteTexto, StringComparison.OrdinalIgnoreCase)))
            {
                return ResultadoVinculacionPostulante.YaVinculado;
            }

            if (actuales.Length > 0)
            {
                LogVinculadoAOtro(_logger, usuarioId);
                return ResultadoVinculacionPostulante.VinculadoAOtroPostulante;
            }

            atributos[SincronizadorUsuariosKeycloakHttp.AtributoPostulanteId] = new JsonArray(postulanteTexto);

            using var actualizacion = KeycloakAdminHttpHelper.CrearPeticionJson(HttpMethod.Put, ruta, token, usuario);
            using var respuestaActualizacion = await _httpClient.SendAsync(actualizacion, ct);
            KeycloakAdminHttpHelper.AsegurarRespuestaExitosa(respuestaActualizacion, operacion);

            return ResultadoVinculacionPostulante.Vinculado;
        }
        catch (DependenciaNoDisponibleException)
        {
            throw;
        }
        catch (OperationCanceledException ex) when (!ct.IsCancellationRequested)
        {
            LogFallo(_logger, operacion, ex);
            throw new DependenciaNoDisponibleException("Keycloak no respondió al registrar el postulante del usuario.");
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or NotSupportedException or InvalidOperationException)
        {
            LogFallo(_logger, operacion, ex);
            throw new DependenciaNoDisponibleException("No fue posible registrar el postulante del usuario en Keycloak.");
        }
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

    [LoggerMessage(
        EventId = 3292,
        Level = LogLevel.Warning,
        Message = "El usuario {UsuarioId} ya tiene otro postulante_id en Keycloak; no se sobrescribe.")]
    private static partial void LogVinculadoAOtro(ILogger logger, Guid usuarioId);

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
