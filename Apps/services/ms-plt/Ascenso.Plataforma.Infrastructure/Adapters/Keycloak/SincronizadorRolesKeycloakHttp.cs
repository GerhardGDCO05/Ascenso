using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Ascenso.Plataforma.Infrastructure.Adapters.Keycloak;

/// <summary>
/// Adaptador HTTP real contra Keycloak Admin REST API con política fail-closed (503).
/// </summary>
internal sealed partial class SincronizadorRolesKeycloakHttp : ISincronizadorRolesKeycloak
{
    private readonly HttpClient _httpClient;
    private readonly OpcionesKeycloakAdmin _opciones;
    private readonly ILogger<SincronizadorRolesKeycloakHttp> _logger;

    public SincronizadorRolesKeycloakHttp(
        HttpClient httpClient,
        OpcionesKeycloakAdmin opciones,
        ILogger<SincronizadorRolesKeycloakHttp> logger)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        ArgumentNullException.ThrowIfNull(opciones);
        ArgumentNullException.ThrowIfNull(logger);

        _httpClient = httpClient;
        _opciones = opciones;
        _logger = logger;
    }

    public async Task SincronizarRolAsync(SolicitudSincronizacionRolKeycloak solicitud, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(solicitud);

        try
        {
            var token = await ObtenerTokenAdminAsync(ct);

            await CrearOActualizarRolRealmAsync(token, solicitud, ct);

            var clientePermisosId = await ObtenerClientUuidAsync(token, _opciones.ClientePermisos, ct);
            var rolesClienteDisponibles = await ListarRolesClienteAsync(token, clientePermisosId, ct);
            var compositesActuales = await ListarCompositesRolAsync(token, solicitud.CodigoRol, ct);

            await SincronizarCompositesAsync(
                token,
                solicitud,
                clientePermisosId,
                rolesClienteDisponibles,
                compositesActuales,
                ct);

            if (solicitud.RequiereRevocacionSesiones)
            {
                await RevocarSesionesUsuariosConRolAsync(token, solicitud.CodigoRol, ct);
            }
        }
        catch (DependenciaNoDisponibleException)
        {
            throw;
        }
        catch (OperationCanceledException ex) when (!ct.IsCancellationRequested)
        {
            LogTimeoutSincronizar(_logger, solicitud.CodigoRol, ex);
            throw new DependenciaNoDisponibleException(
                "Keycloak Admin no respondió dentro del tiempo límite al sincronizar roles.");
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or InvalidOperationException)
        {
            LogErrorSincronizar(_logger, solicitud.CodigoRol, ex);
            throw new DependenciaNoDisponibleException(
                "No fue posible sincronizar el rol con Keycloak Admin.");
        }
    }

    public async Task EliminarRolAsync(string codigoRol, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(codigoRol))
        {
            throw new ArgumentException("El código del rol es obligatorio.", nameof(codigoRol));
        }

        try
        {
            var token = await ObtenerTokenAdminAsync(ct);

            await RevocarSesionesUsuariosConRolAsync(token, codigoRol, ct, ignorarSiNoExiste: true);

            using var peticion = CrearPeticion(
                HttpMethod.Delete,
                $"admin/realms/{Uri.EscapeDataString(_opciones.Realm)}/roles/{Uri.EscapeDataString(codigoRol)}",
                token);

            using var respuesta = await _httpClient.SendAsync(peticion, ct);
            if (respuesta.StatusCode == HttpStatusCode.NotFound)
            {
                return;
            }

            AsegurarRespuestaExitosa(respuesta, "eliminar rol en Keycloak");
        }
        catch (DependenciaNoDisponibleException)
        {
            throw;
        }
        catch (OperationCanceledException ex) when (!ct.IsCancellationRequested)
        {
            LogTimeoutEliminar(_logger, codigoRol, ex);
            throw new DependenciaNoDisponibleException(
                "Keycloak Admin no respondió dentro del tiempo límite al eliminar el rol.");
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or InvalidOperationException)
        {
            LogErrorEliminar(_logger, codigoRol, ex);
            throw new DependenciaNoDisponibleException(
                "No fue posible eliminar el rol en Keycloak Admin.");
        }
    }

    [LoggerMessage(
        EventId = 3711,
        Level = LogLevel.Error,
        Message = "Tiempo de espera agotado al sincronizar el rol {CodigoRol} con Keycloak.")]
    private static partial void LogTimeoutSincronizar(ILogger logger, string codigoRol, Exception excepcion);

    [LoggerMessage(
        EventId = 3712,
        Level = LogLevel.Error,
        Message = "Error de comunicación al sincronizar el rol {CodigoRol} con Keycloak.")]
    private static partial void LogErrorSincronizar(ILogger logger, string codigoRol, Exception excepcion);

    [LoggerMessage(
        EventId = 3713,
        Level = LogLevel.Error,
        Message = "Tiempo de espera agotado al eliminar el rol {CodigoRol} en Keycloak.")]
    private static partial void LogTimeoutEliminar(ILogger logger, string codigoRol, Exception excepcion);

    [LoggerMessage(
        EventId = 3714,
        Level = LogLevel.Error,
        Message = "Error al eliminar el rol {CodigoRol} en Keycloak.")]
    private static partial void LogErrorEliminar(ILogger logger, string codigoRol, Exception excepcion);

    private async Task<string> ObtenerTokenAdminAsync(CancellationToken ct)
    {
        var formulario = new Dictionary<string, string>
        {
            ["grant_type"] = "client_credentials",
            ["client_id"] = _opciones.ClientId,
            ["client_secret"] = _opciones.ClientSecret
        };

        using var peticion = new HttpRequestMessage(
            HttpMethod.Post,
            $"realms/{Uri.EscapeDataString(_opciones.Realm)}/protocol/openid-connect/token")
        {
            Content = new FormUrlEncodedContent(formulario)
        };

        using var respuesta = await _httpClient.SendAsync(peticion, ct);
        AsegurarRespuestaExitosa(respuesta, "obtener token administrativo de Keycloak");

        var cuerpo = await respuesta.Content.ReadFromJsonAsync<TokenAdminRespuesta>(cancellationToken: ct);
        if (cuerpo is null || string.IsNullOrWhiteSpace(cuerpo.AccessToken))
        {
            throw new DependenciaNoDisponibleException("Keycloak Admin devolvió una respuesta de token inválida.");
        }

        return cuerpo.AccessToken;
    }

    private async Task CrearOActualizarRolRealmAsync(
        string token,
        SolicitudSincronizacionRolKeycloak solicitud,
        CancellationToken ct)
    {
        var rutaRol = $"admin/realms/{Uri.EscapeDataString(_opciones.Realm)}/roles/{Uri.EscapeDataString(solicitud.CodigoRol)}";
        using var consulta = CrearPeticion(HttpMethod.Get, rutaRol, token);
        using var respuestaConsulta = await _httpClient.SendAsync(consulta, ct);

        var representacion = new RolKeycloakRepresentacion
        {
            Name = solicitud.CodigoRol,
            Description = solicitud.Descripcion,
            Composite = true
        };

        if (respuestaConsulta.StatusCode == HttpStatusCode.NotFound)
        {
            using var creacion = CrearPeticionJson(
                HttpMethod.Post,
                $"admin/realms/{Uri.EscapeDataString(_opciones.Realm)}/roles",
                token,
                representacion);

            using var respuestaCreacion = await _httpClient.SendAsync(creacion, ct);
            AsegurarRespuestaExitosa(respuestaCreacion, "crear rol de realm en Keycloak");
            return;
        }

        AsegurarRespuestaExitosa(respuestaConsulta, "consultar rol existente en Keycloak");

        using var actualizacion = CrearPeticionJson(HttpMethod.Put, rutaRol, token, representacion);
        using var respuestaActualizacion = await _httpClient.SendAsync(actualizacion, ct);
        AsegurarRespuestaExitosa(respuestaActualizacion, "actualizar rol de realm en Keycloak");
    }

    private async Task<string> ObtenerClientUuidAsync(string token, string clientId, CancellationToken ct)
    {
        var ruta = $"admin/realms/{Uri.EscapeDataString(_opciones.Realm)}/clients?clientId={Uri.EscapeDataString(clientId)}";
        using var peticion = CrearPeticion(HttpMethod.Get, ruta, token);
        using var respuesta = await _httpClient.SendAsync(peticion, ct);
        AsegurarRespuestaExitosa(respuesta, "consultar cliente de permisos en Keycloak");

        var clientes = await respuesta.Content.ReadFromJsonAsync<List<ClienteKeycloakRepresentacion>>(cancellationToken: ct);
        var cliente = clientes?.FirstOrDefault(c => string.Equals(c.ClientId, clientId, StringComparison.Ordinal))
            ?? clientes?.FirstOrDefault();

        if (cliente is null || string.IsNullOrWhiteSpace(cliente.Id))
        {
            throw new DependenciaNoDisponibleException(
                $"No se encontró el cliente '{clientId}' en el realm '{_opciones.Realm}' de Keycloak.");
        }

        return cliente.Id;
    }

    private async Task<Dictionary<string, RolKeycloakRepresentacion>> ListarRolesClienteAsync(
        string token,
        string clientUuid,
        CancellationToken ct)
    {
        var ruta = $"admin/realms/{Uri.EscapeDataString(_opciones.Realm)}/clients/{Uri.EscapeDataString(clientUuid)}/roles";
        using var peticion = CrearPeticion(HttpMethod.Get, ruta, token);
        using var respuesta = await _httpClient.SendAsync(peticion, ct);
        AsegurarRespuestaExitosa(respuesta, "listar roles del cliente de permisos en Keycloak");

        var roles = await respuesta.Content.ReadFromJsonAsync<List<RolKeycloakRepresentacion>>(cancellationToken: ct) ?? [];
        return roles
            .Where(r => !string.IsNullOrWhiteSpace(r.Name))
            .ToDictionary(r => r.Name!, StringComparer.Ordinal);
    }

    private async Task<List<RolKeycloakRepresentacion>> ListarCompositesRolAsync(
        string token,
        string codigoRol,
        CancellationToken ct)
    {
        var ruta = $"admin/realms/{Uri.EscapeDataString(_opciones.Realm)}/roles/{Uri.EscapeDataString(codigoRol)}/composites";
        using var peticion = CrearPeticion(HttpMethod.Get, ruta, token);
        using var respuesta = await _httpClient.SendAsync(peticion, ct);
        AsegurarRespuestaExitosa(respuesta, "listar permisos compuestos del rol en Keycloak");

        return await respuesta.Content.ReadFromJsonAsync<List<RolKeycloakRepresentacion>>(cancellationToken: ct) ?? [];
    }

    private async Task SincronizarCompositesAsync(
        string token,
        SolicitudSincronizacionRolKeycloak solicitud,
        string clientUuid,
        Dictionary<string, RolKeycloakRepresentacion> rolesClienteDisponibles,
        List<RolKeycloakRepresentacion> compositesActuales,
        CancellationToken ct)
    {
        var rutaComposites = $"admin/realms/{Uri.EscapeDataString(_opciones.Realm)}/roles/{Uri.EscapeDataString(solicitud.CodigoRol)}/composites";

        var deseadosPermisos = solicitud.PermisosCodigos.ToHashSet(StringComparer.Ordinal);
        var actualesClientePorNombre = compositesActuales
            .Where(c => c.ClientRole && string.Equals(c.ContainerId, clientUuid, StringComparison.Ordinal))
            .Where(c => !string.IsNullOrWhiteSpace(c.Name))
            .ToDictionary(c => c.Name!, StringComparer.Ordinal);

        var faltantes = new List<RolKeycloakRepresentacion>();

        foreach (var codigoPermiso in deseadosPermisos)
        {
            if (actualesClientePorNombre.ContainsKey(codigoPermiso))
            {
                continue;
            }

            if (!rolesClienteDisponibles.TryGetValue(codigoPermiso, out var rolCliente))
            {
                throw new DependenciaNoDisponibleException(
                    $"El permiso '{codigoPermiso}' no existe en el cliente '{_opciones.ClientePermisos}' de Keycloak.");
            }

            faltantes.Add(new RolKeycloakRepresentacion
            {
                Id = rolCliente.Id,
                Name = rolCliente.Name,
                ContainerId = clientUuid,
                ClientRole = true
            });
        }

        var sobrantes = actualesClientePorNombre.Values
            .Where(c => !deseadosPermisos.Contains(c.Name!))
            .ToList();

        var marcaActual = compositesActuales.FirstOrDefault(c =>
            !c.ClientRole
            && string.Equals(c.Name, _opciones.RolMarca2Fa, StringComparison.Ordinal));

        if (solicitud.Exige2FA && marcaActual is null)
        {
            var rolMarca2Fa = await ObtenerRolRealmOpcionalAsync(token, _opciones.RolMarca2Fa, ct);
            if (rolMarca2Fa is not null)
            {
                faltantes.Add(rolMarca2Fa);
            }
        }
        else if (!solicitud.Exige2FA && marcaActual is not null)
        {
            sobrantes.Add(marcaActual);
        }

        if (faltantes.Count > 0)
        {
            using var agregar = CrearPeticionJson(HttpMethod.Post, rutaComposites, token, faltantes);
            using var respuestaAgregar = await _httpClient.SendAsync(agregar, ct);
            AsegurarRespuestaExitosa(respuestaAgregar, "agregar permisos compuestos al rol en Keycloak");
        }

        if (sobrantes.Count > 0)
        {
            using var quitar = CrearPeticionJson(HttpMethod.Delete, rutaComposites, token, sobrantes);
            using var respuestaQuitar = await _httpClient.SendAsync(quitar, ct);
            AsegurarRespuestaExitosa(respuestaQuitar, "remover permisos compuestos del rol en Keycloak");
        }
    }

    private async Task<RolKeycloakRepresentacion?> ObtenerRolRealmOpcionalAsync(
        string token,
        string nombreRol,
        CancellationToken ct)
    {
        var ruta = $"admin/realms/{Uri.EscapeDataString(_opciones.Realm)}/roles/{Uri.EscapeDataString(nombreRol)}";
        using var peticion = CrearPeticion(HttpMethod.Get, ruta, token);
        using var respuesta = await _httpClient.SendAsync(peticion, ct);

        if (respuesta.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        AsegurarRespuestaExitosa(respuesta, $"consultar rol '{nombreRol}' en Keycloak");
        return await respuesta.Content.ReadFromJsonAsync<RolKeycloakRepresentacion>(cancellationToken: ct);
    }

    private async Task RevocarSesionesUsuariosConRolAsync(
        string token,
        string codigoRol,
        CancellationToken ct,
        bool ignorarSiNoExiste = false)
    {
        var rutaUsuarios = $"admin/realms/{Uri.EscapeDataString(_opciones.Realm)}/roles/{Uri.EscapeDataString(codigoRol)}/users";
        using var consultaUsuarios = CrearPeticion(HttpMethod.Get, rutaUsuarios, token);
        using var respuestaUsuarios = await _httpClient.SendAsync(consultaUsuarios, ct);

        if (ignorarSiNoExiste && respuestaUsuarios.StatusCode == HttpStatusCode.NotFound)
        {
            return;
        }

        AsegurarRespuestaExitosa(respuestaUsuarios, "listar usuarios afectados para revocación de sesiones");

        var usuarios = await respuestaUsuarios.Content.ReadFromJsonAsync<List<UsuarioKeycloakRepresentacion>>(cancellationToken: ct) ?? [];

        foreach (var usuario in usuarios.Where(u => !string.IsNullOrWhiteSpace(u.Id)))
        {
            var rutaLogout = $"admin/realms/{Uri.EscapeDataString(_opciones.Realm)}/users/{Uri.EscapeDataString(usuario.Id!)}/logout";
            using var logout = CrearPeticion(HttpMethod.Post, rutaLogout, token);
            using var respuestaLogout = await _httpClient.SendAsync(logout, ct);
            AsegurarRespuestaExitosa(respuestaLogout, $"revocar sesiones del usuario '{usuario.Id}' en Keycloak");
        }
    }

    private static HttpRequestMessage CrearPeticion(HttpMethod metodo, string rutaRelativa, string token)
    {
        var peticion = new HttpRequestMessage(metodo, rutaRelativa);
        peticion.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return peticion;
    }

    private static HttpRequestMessage CrearPeticionJson<T>(
        HttpMethod metodo,
        string rutaRelativa,
        string token,
        T cuerpo)
    {
        var peticion = CrearPeticion(metodo, rutaRelativa, token);
        peticion.Content = JsonContent.Create(cuerpo);
        return peticion;
    }

    private static void AsegurarRespuestaExitosa(HttpResponseMessage respuesta, string operacion)
    {
        if (respuesta.IsSuccessStatusCode)
        {
            return;
        }

        throw new DependenciaNoDisponibleException(
            $"Keycloak Admin respondió con HTTP {(int)respuesta.StatusCode} al intentar {operacion}.");
    }

    private sealed class TokenAdminRespuesta
    {
        [JsonPropertyName("access_token")]
        public string AccessToken { get; init; } = string.Empty;
    }

    private sealed class ClienteKeycloakRepresentacion
    {
        [JsonPropertyName("id")]
        public string? Id { get; init; }

        [JsonPropertyName("clientId")]
        public string? ClientId { get; init; }
    }

    private sealed class RolKeycloakRepresentacion
    {
        [JsonPropertyName("id")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Id { get; init; }

        [JsonPropertyName("name")]
        public string? Name { get; init; }

        [JsonPropertyName("description")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Description { get; init; }

        [JsonPropertyName("composite")]
        public bool Composite { get; init; }

        [JsonPropertyName("clientRole")]
        public bool ClientRole { get; init; }

        [JsonPropertyName("containerId")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? ContainerId { get; init; }
    }

    private sealed class UsuarioKeycloakRepresentacion
    {
        [JsonPropertyName("id")]
        public string? Id { get; init; }
    }
}
