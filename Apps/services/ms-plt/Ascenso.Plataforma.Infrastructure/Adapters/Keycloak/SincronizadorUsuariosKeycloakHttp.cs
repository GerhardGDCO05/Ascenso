using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Ascenso.Plataforma.Infrastructure.Adapters.Keycloak;

/// <summary>
/// Adaptador HTTP real contra Keycloak Admin REST API para el ciclo de vida de usuarios internos,
/// acciones obligatorias (<c>CONFIGURE_TOTP</c>), alcance (<c>programa_ids</c>) y revocación inmediata (503 fail-closed).
/// </summary>
internal sealed partial class SincronizadorUsuariosKeycloakHttp : ISincronizadorUsuariosKeycloak
{
    public const string AccionUpdatePassword = "UPDATE_PASSWORD";
    public const string AccionConfigureTotp = "CONFIGURE_TOTP";
    public const string AtributoProgramaIds = "programa_ids";
    public const string AtributoPostulanteId = "postulante_id";

    private readonly HttpClient _httpClient;
    private readonly OpcionesKeycloakAdmin _opciones;
    private readonly ILogger<SincronizadorUsuariosKeycloakHttp> _logger;

    public SincronizadorUsuariosKeycloakHttp(
        HttpClient httpClient,
        OpcionesKeycloakAdmin opciones,
        ILogger<SincronizadorUsuariosKeycloakHttp> logger)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        ArgumentNullException.ThrowIfNull(opciones);
        ArgumentNullException.ThrowIfNull(logger);

        _httpClient = httpClient;
        _opciones = opciones;
        _logger = logger;
    }

    public async Task<ResultadoUsuarioKeycloak> CrearUsuarioAsync(
        SolicitudCreacionUsuarioKeycloak solicitud,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(solicitud);

        try
        {
            var token = await KeycloakAdminHttpHelper.ObtenerTokenAdminAsync(_httpClient, _opciones, ct);
            var usuarioExistente = await BuscarUsuarioPorEmailAsync(token, solicitud.Email, ct);

            string userId;
            if (usuarioExistente is null)
            {
                userId = await CrearUsuarioEnKeycloakAsync(token, solicitud, ct);
            }
            else
            {
                userId = usuarioExistente.Id!;
                await ActualizarAtributosYAccionesAsync(
                    token,
                    userId,
                    solicitud.Requiere2FA,
                    solicitud.ProgramaIds,
                    usuarioExistente.RequiredActions,
                    usuarioExistente.Attributes,
                    habilitado: true,
                    ct);
            }

            await SincronizarRolesRealmUsuarioAsync(token, userId, solicitud.RolesCodigos, ct);
            return new ResultadoUsuarioKeycloak(userId);
        }
        catch (DependenciaNoDisponibleException)
        {
            throw;
        }
        catch (OperationCanceledException ex) when (!ct.IsCancellationRequested)
        {
            LogTimeoutUsuario(_logger, solicitud.Email, ex);
            throw new DependenciaNoDisponibleException(
                "El servicio de identidad no respondió dentro del tiempo límite al aprovisionar el usuario.");
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or InvalidOperationException)
        {
            LogErrorUsuario(_logger, solicitud.Email, ex);
            throw new DependenciaNoDisponibleException(
                "No fue posible aprovisionar el usuario en el servicio de identidad.");
        }
    }

    public async Task ActualizarUsuarioAsync(
        SolicitudActualizacionUsuarioKeycloak solicitud,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(solicitud);

        try
        {
            var token = await KeycloakAdminHttpHelper.ObtenerTokenAdminAsync(_httpClient, _opciones, ct);
            var usuarioKc = await ResolverUsuarioKeycloakAsync(token, solicitud.KeycloakSubjectId, solicitud.Email, ct);

            await ActualizarAtributosYAccionesAsync(
                token,
                usuarioKc.Id!,
                solicitud.Requiere2FA,
                solicitud.ProgramaIds,
                usuarioKc.RequiredActions,
                usuarioKc.Attributes,
                habilitado: null,
                ct);

            await SincronizarRolesRealmUsuarioAsync(token, usuarioKc.Id!, solicitud.RolesCodigos, ct);

            if (solicitud.RequiereRevocacionSesiones)
            {
                await RevocarSesionesUsuarioAsync(token, usuarioKc.Id!, ct);
            }
        }
        catch (DependenciaNoDisponibleException)
        {
            throw;
        }
        catch (OperationCanceledException ex) when (!ct.IsCancellationRequested)
        {
            LogTimeoutUsuario(_logger, solicitud.Email, ex);
            throw new DependenciaNoDisponibleException(
                "El servicio de identidad no respondió dentro del tiempo límite al actualizar el usuario.");
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or InvalidOperationException)
        {
            LogErrorUsuario(_logger, solicitud.Email, ex);
            throw new DependenciaNoDisponibleException(
                "No fue posible actualizar el usuario en el servicio de identidad.");
        }
    }

    public async Task DesactivarUsuarioAsync(
        string? keycloakSubjectId,
        string email,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(email);

        try
        {
            var token = await KeycloakAdminHttpHelper.ObtenerTokenAdminAsync(_httpClient, _opciones, ct);
            var usuarioKc = await ResolverUsuarioKeycloakAsync(token, keycloakSubjectId, email, ct);

            var rutaUsuario = $"admin/realms/{Uri.EscapeDataString(_opciones.Realm)}/users/{Uri.EscapeDataString(usuarioKc.Id!)}";
            using var peticion = KeycloakAdminHttpHelper.CrearPeticionJson(
                HttpMethod.Put,
                rutaUsuario,
                token,
                new { enabled = false });

            using var respuesta = await _httpClient.SendAsync(peticion, ct);
            KeycloakAdminHttpHelper.AsegurarRespuestaExitosa(respuesta, "deshabilitar usuario en Keycloak");

            await RevocarSesionesUsuarioAsync(token, usuarioKc.Id!, ct);
        }
        catch (DependenciaNoDisponibleException)
        {
            throw;
        }
        catch (OperationCanceledException ex) when (!ct.IsCancellationRequested)
        {
            LogTimeoutUsuario(_logger, email, ex);
            throw new DependenciaNoDisponibleException(
                "El servicio de identidad no respondió dentro del tiempo límite al desactivar el usuario.");
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or InvalidOperationException)
        {
            LogErrorUsuario(_logger, email, ex);
            throw new DependenciaNoDisponibleException(
                "No fue posible desactivar el usuario en el servicio de identidad.");
        }
    }

    public async Task ActivarUsuarioAsync(
        string? keycloakSubjectId,
        string email,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(email);

        try
        {
            var token = await KeycloakAdminHttpHelper.ObtenerTokenAdminAsync(_httpClient, _opciones, ct);
            var usuarioKc = await ResolverUsuarioKeycloakAsync(token, keycloakSubjectId, email, ct);

            var rutaUsuario = $"admin/realms/{Uri.EscapeDataString(_opciones.Realm)}/users/{Uri.EscapeDataString(usuarioKc.Id!)}";
            using var peticion = KeycloakAdminHttpHelper.CrearPeticionJson(
                HttpMethod.Put,
                rutaUsuario,
                token,
                new { enabled = true });

            using var respuesta = await _httpClient.SendAsync(peticion, ct);
            KeycloakAdminHttpHelper.AsegurarRespuestaExitosa(respuesta, "habilitar usuario en Keycloak");
        }
        catch (DependenciaNoDisponibleException)
        {
            throw;
        }
        catch (OperationCanceledException ex) when (!ct.IsCancellationRequested)
        {
            LogTimeoutUsuario(_logger, email, ex);
            throw new DependenciaNoDisponibleException(
                "El servicio de identidad no respondió dentro del tiempo límite al activar el usuario.");
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or InvalidOperationException)
        {
            LogErrorUsuario(_logger, email, ex);
            throw new DependenciaNoDisponibleException(
                "No fue posible activar el usuario en el servicio de identidad.");
        }
    }

    public async Task<ResultadoAsignacionRolExterno> AsignarRolRealmPorPostulanteIdAsync(
        Guid postulanteId,
        string codigoRol,
        CancellationToken ct = default)
    {
        if (postulanteId == Guid.Empty)
        {
            throw new ArgumentException("El identificador de postulante es obligatorio.", nameof(postulanteId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(codigoRol);

        var postulanteTexto = postulanteId.ToString("D");

        try
        {
            var token = await KeycloakAdminHttpHelper.ObtenerTokenAdminAsync(_httpClient, _opciones, ct);
            var query = Uri.EscapeDataString($"{AtributoPostulanteId}:{postulanteTexto}");
            var rutaBuscar = $"admin/realms/{Uri.EscapeDataString(_opciones.Realm)}/users?q={query}&exact=true";

            using var peticionBuscar = KeycloakAdminHttpHelper.CrearPeticion(HttpMethod.Get, rutaBuscar, token);
            using var respuestaBuscar = await _httpClient.SendAsync(peticionBuscar, ct);
            KeycloakAdminHttpHelper.AsegurarRespuestaExitosa(respuestaBuscar, "buscar usuario por postulante_id en Keycloak");

            var candidatos = await respuestaBuscar.Content
                .ReadFromJsonAsync<List<UsuarioKeycloakRepresentacion>>(cancellationToken: ct) ?? [];

            var usuario = candidatos.FirstOrDefault(u =>
                !string.IsNullOrWhiteSpace(u.Id)
                && u.Attributes is not null
                && u.Attributes.TryGetValue(AtributoPostulanteId, out var valores)
                && valores.Any(v => string.Equals(v?.Trim(), postulanteTexto, StringComparison.OrdinalIgnoreCase)));

            if (usuario?.Id is null)
            {
                return ResultadoAsignacionRolExterno.UsuarioNoEncontrado;
            }

            var rutaMappings = $"admin/realms/{Uri.EscapeDataString(_opciones.Realm)}/users/{Uri.EscapeDataString(usuario.Id)}/role-mappings/realm";
            using var consultaActuales = KeycloakAdminHttpHelper.CrearPeticion(HttpMethod.Get, rutaMappings, token);
            using var respuestaActuales = await _httpClient.SendAsync(consultaActuales, ct);
            KeycloakAdminHttpHelper.AsegurarRespuestaExitosa(respuestaActuales, "listar roles del usuario en Keycloak");

            var rolesActuales = await respuestaActuales.Content
                .ReadFromJsonAsync<List<RolRealmKeycloakRepresentacion>>(cancellationToken: ct) ?? [];

            if (rolesActuales.Any(r => string.Equals(r.Name, codigoRol, StringComparison.Ordinal)))
            {
                return ResultadoAsignacionRolExterno.YaTeniaRol;
            }

            var rutaRol = $"admin/realms/{Uri.EscapeDataString(_opciones.Realm)}/roles/{Uri.EscapeDataString(codigoRol)}";
            using var consultaRol = KeycloakAdminHttpHelper.CrearPeticion(HttpMethod.Get, rutaRol, token);
            using var respuestaRol = await _httpClient.SendAsync(consultaRol, ct);
            KeycloakAdminHttpHelper.AsegurarRespuestaExitosa(respuestaRol, $"consultar rol '{codigoRol}' en Keycloak");

            var rolKc = await respuestaRol.Content.ReadFromJsonAsync<RolRealmKeycloakRepresentacion>(cancellationToken: ct);
            if (rolKc is null || string.IsNullOrWhiteSpace(rolKc.Id))
            {
                throw new DependenciaNoDisponibleException(
                    $"No se encontró el rol '{codigoRol}' en Keycloak para asignarlo al usuario.");
            }

            // Operación estrictamente aditiva: preserva POSTULANTE, roles técnicos y sesiones activas.
            using var peticionAgregar = KeycloakAdminHttpHelper.CrearPeticionJson(
                HttpMethod.Post,
                rutaMappings,
                token,
                new[] { rolKc });
            using var respuestaAgregar = await _httpClient.SendAsync(peticionAgregar, ct);
            KeycloakAdminHttpHelper.AsegurarRespuestaExitosa(respuestaAgregar, $"asignar rol '{codigoRol}' al usuario en Keycloak");

            return ResultadoAsignacionRolExterno.Asignado;
        }
        catch (DependenciaNoDisponibleException)
        {
            throw;
        }
        catch (OperationCanceledException ex) when (!ct.IsCancellationRequested)
        {
            LogTimeoutUsuario(_logger, postulanteTexto, ex);
            throw new DependenciaNoDisponibleException(
                "El servicio de identidad no respondió dentro del tiempo límite al asignar el rol BECARIO.");
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or InvalidOperationException)
        {
            LogErrorUsuario(_logger, postulanteTexto, ex);
            throw new DependenciaNoDisponibleException(
                "No fue posible asignar el rol BECARIO en el servicio de identidad.");
        }
    }

    private async Task<string> CrearUsuarioEnKeycloakAsync(
        string token,
        SolicitudCreacionUsuarioKeycloak solicitud,
        CancellationToken ct)
    {
        var accionesRequeridas = new List<string> { AccionUpdatePassword };
        if (solicitud.Requiere2FA)
        {
            accionesRequeridas.Add(AccionConfigureTotp);
        }

        var atributos = new Dictionary<string, string[]>
        {
            [AtributoProgramaIds] = solicitud.ProgramaIds.Select(id => id.ToString()).ToArray(),
            ["plataforma_usuario_id"] = [solicitud.UsuarioPlataformaId.ToString()]
        };

        var cuerpo = new UsuarioKeycloakRepresentacion
        {
            Username = solicitud.Email,
            Email = solicitud.Email,
            FirstName = solicitud.Nombres,
            LastName = solicitud.Apellidos,
            Enabled = true,
            EmailVerified = false,
            RequiredActions = accionesRequeridas,
            Attributes = atributos
        };

        var ruta = $"admin/realms/{Uri.EscapeDataString(_opciones.Realm)}/users";
        using var peticion = KeycloakAdminHttpHelper.CrearPeticionJson(HttpMethod.Post, ruta, token, cuerpo);
        using var respuesta = await _httpClient.SendAsync(peticion, ct);
        KeycloakAdminHttpHelper.AsegurarRespuestaExitosa(respuesta, "crear usuario en Keycloak");

        var ubicacion = respuesta.Headers.Location?.ToString();
        if (!string.IsNullOrWhiteSpace(ubicacion))
        {
            var segmentoId = ubicacion.TrimEnd('/').Split('/').LastOrDefault();
            if (!string.IsNullOrWhiteSpace(segmentoId))
            {
                return segmentoId;
            }
        }

        var buscado = await BuscarUsuarioPorEmailAsync(token, solicitud.Email, ct);
        if (buscado?.Id is not null)
        {
            return buscado.Id;
        }

        throw new DependenciaNoDisponibleException(
            "Keycloak creó el usuario pero no devolvió su identificador de sujeto.");
    }

    private async Task<UsuarioKeycloakRepresentacion> ResolverUsuarioKeycloakAsync(
        string token,
        string? keycloakSubjectId,
        string email,
        CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(keycloakSubjectId))
        {
            var ruta = $"admin/realms/{Uri.EscapeDataString(_opciones.Realm)}/users/{Uri.EscapeDataString(keycloakSubjectId)}";
            using var consulta = KeycloakAdminHttpHelper.CrearPeticion(HttpMethod.Get, ruta, token);
            using var respuesta = await _httpClient.SendAsync(consulta, ct);

            if (respuesta.IsSuccessStatusCode)
            {
                var encontrado = await respuesta.Content.ReadFromJsonAsync<UsuarioKeycloakRepresentacion>(cancellationToken: ct);
                if (encontrado is not null && !string.IsNullOrWhiteSpace(encontrado.Id))
                {
                    return encontrado;
                }
            }
            else if (respuesta.StatusCode != HttpStatusCode.NotFound)
            {
                KeycloakAdminHttpHelper.AsegurarRespuestaExitosa(respuesta, "consultar usuario en Keycloak");
            }
        }

        var porEmail = await BuscarUsuarioPorEmailAsync(token, email, ct);
        if (porEmail is null || string.IsNullOrWhiteSpace(porEmail.Id))
        {
            throw new DependenciaNoDisponibleException(
                $"No se encontró la cuenta '{email}' en el realm '{_opciones.Realm}' de Keycloak.");
        }

        return porEmail;
    }

    private async Task<UsuarioKeycloakRepresentacion?> BuscarUsuarioPorEmailAsync(
        string token,
        string email,
        CancellationToken ct)
    {
        var ruta = $"admin/realms/{Uri.EscapeDataString(_opciones.Realm)}/users?email={Uri.EscapeDataString(email)}&exact=true";
        using var peticion = KeycloakAdminHttpHelper.CrearPeticion(HttpMethod.Get, ruta, token);
        using var respuesta = await _httpClient.SendAsync(peticion, ct);
        KeycloakAdminHttpHelper.AsegurarRespuestaExitosa(respuesta, "buscar usuario por correo en Keycloak");

        var lista = await respuesta.Content.ReadFromJsonAsync<List<UsuarioKeycloakRepresentacion>>(cancellationToken: ct);
        return lista?.FirstOrDefault(u => !string.IsNullOrWhiteSpace(u.Id));
    }

    private async Task ActualizarAtributosYAccionesAsync(
        string token,
        string userId,
        bool requiere2FA,
        IReadOnlyList<Guid> programaIds,
        IReadOnlyList<string>? accionesExistentes,
        Dictionary<string, string[]>? atributosExistentes,
        bool? habilitado,
        CancellationToken ct)
    {
        var acciones = (accionesExistentes ?? [])
            .Where(a => !string.IsNullOrWhiteSpace(a))
            .ToHashSet(StringComparer.Ordinal);

        if (requiere2FA)
        {
            acciones.Add(AccionConfigureTotp);
        }
        else
        {
            acciones.Remove(AccionConfigureTotp);
        }

        var atributosActualizados = atributosExistentes is not null
            ? new Dictionary<string, string[]>(atributosExistentes, StringComparer.Ordinal)
            : new Dictionary<string, string[]>(StringComparer.Ordinal);

        atributosActualizados[AtributoProgramaIds] = programaIds.Select(id => id.ToString()).ToArray();

        var cuerpo = new UsuarioActualizacionKeycloakRepresentacion
        {
            Enabled = habilitado,
            RequiredActions = acciones.OrderBy(a => a, StringComparer.Ordinal).ToArray(),
            Attributes = atributosActualizados
        };

        var ruta = $"admin/realms/{Uri.EscapeDataString(_opciones.Realm)}/users/{Uri.EscapeDataString(userId)}";
        using var peticion = KeycloakAdminHttpHelper.CrearPeticionJson(HttpMethod.Put, ruta, token, cuerpo);
        using var respuesta = await _httpClient.SendAsync(peticion, ct);
        KeycloakAdminHttpHelper.AsegurarRespuestaExitosa(respuesta, "actualizar atributos de usuario en Keycloak");
    }

    private async Task SincronizarRolesRealmUsuarioAsync(
        string token,
        string userId,
        IReadOnlyList<string> rolesDeseadosCodigos,
        CancellationToken ct)
    {
        var rutaMappings = $"admin/realms/{Uri.EscapeDataString(_opciones.Realm)}/users/{Uri.EscapeDataString(userId)}/role-mappings/realm";
        using var consultaActuales = KeycloakAdminHttpHelper.CrearPeticion(HttpMethod.Get, rutaMappings, token);
        using var respuestaActuales = await _httpClient.SendAsync(consultaActuales, ct);
        KeycloakAdminHttpHelper.AsegurarRespuestaExitosa(respuestaActuales, "listar roles del usuario en Keycloak");

        var rolesActuales = await respuestaActuales.Content.ReadFromJsonAsync<List<RolRealmKeycloakRepresentacion>>(cancellationToken: ct) ?? [];
        var actualesPorNombre = rolesActuales
            .Where(r => !string.IsNullOrWhiteSpace(r.Name))
            .ToDictionary(r => r.Name!, StringComparer.Ordinal);

        var deseados = rolesDeseadosCodigos.ToHashSet(StringComparer.Ordinal);
        var faltantes = new List<RolRealmKeycloakRepresentacion>();

        foreach (var codigoRol in deseados)
        {
            if (actualesPorNombre.ContainsKey(codigoRol))
            {
                continue;
            }

            var rutaRol = $"admin/realms/{Uri.EscapeDataString(_opciones.Realm)}/roles/{Uri.EscapeDataString(codigoRol)}";
            using var consultaRol = KeycloakAdminHttpHelper.CrearPeticion(HttpMethod.Get, rutaRol, token);
            using var respuestaRol = await _httpClient.SendAsync(consultaRol, ct);
            KeycloakAdminHttpHelper.AsegurarRespuestaExitosa(respuestaRol, $"consultar rol '{codigoRol}' en Keycloak");

            var rolKc = await respuestaRol.Content.ReadFromJsonAsync<RolRealmKeycloakRepresentacion>(cancellationToken: ct);
            if (rolKc is null || string.IsNullOrWhiteSpace(rolKc.Id))
            {
                throw new DependenciaNoDisponibleException(
                    $"No se encontró el rol '{codigoRol}' en Keycloak para asignarlo al usuario.");
            }

            faltantes.Add(rolKc);
        }

        var sobrantes = rolesActuales
            .Where(r => !string.IsNullOrWhiteSpace(r.Name)
                && !EsRolTecnicoKeycloak(r.Name!)
                && !deseados.Contains(r.Name!))
            .ToList();

        if (faltantes.Count > 0)
        {
            using var agregar = KeycloakAdminHttpHelper.CrearPeticionJson(HttpMethod.Post, rutaMappings, token, faltantes);
            using var respuestaAgregar = await _httpClient.SendAsync(agregar, ct);
            KeycloakAdminHttpHelper.AsegurarRespuestaExitosa(respuestaAgregar, "asignar roles al usuario en Keycloak");
        }

        if (sobrantes.Count > 0)
        {
            using var quitar = KeycloakAdminHttpHelper.CrearPeticionJson(HttpMethod.Delete, rutaMappings, token, sobrantes);
            using var respuestaQuitar = await _httpClient.SendAsync(quitar, ct);
            KeycloakAdminHttpHelper.AsegurarRespuestaExitosa(respuestaQuitar, "revocar roles al usuario en Keycloak");
        }
    }

    private static bool EsRolTecnicoKeycloak(string nombreRol)
        => nombreRol.StartsWith("default-roles-", StringComparison.OrdinalIgnoreCase)
            || string.Equals(nombreRol, "offline_access", StringComparison.OrdinalIgnoreCase)
            || string.Equals(nombreRol, "uma_authorization", StringComparison.OrdinalIgnoreCase);

    private async Task RevocarSesionesUsuarioAsync(string token, string userId, CancellationToken ct)
    {
        var rutaLogout = $"admin/realms/{Uri.EscapeDataString(_opciones.Realm)}/users/{Uri.EscapeDataString(userId)}/logout";
        using var logout = KeycloakAdminHttpHelper.CrearPeticion(HttpMethod.Post, rutaLogout, token);
        using var respuestaLogout = await _httpClient.SendAsync(logout, ct);
        KeycloakAdminHttpHelper.AsegurarRespuestaExitosa(respuestaLogout, "revocar sesiones activas del usuario en Keycloak");
    }

    [LoggerMessage(
        EventId = 3731,
        Level = LogLevel.Error,
        Message = "Tiempo de espera agotado al sincronizar el usuario {Email} con Keycloak.")]
    private static partial void LogTimeoutUsuario(ILogger logger, string email, Exception excepcion);

    [LoggerMessage(
        EventId = 3732,
        Level = LogLevel.Error,
        Message = "Error de comunicación al sincronizar el usuario {Email} con Keycloak.")]
    private static partial void LogErrorUsuario(ILogger logger, string email, Exception excepcion);

    private sealed class UsuarioKeycloakRepresentacion
    {
        [JsonPropertyName("id")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Id { get; init; }

        [JsonPropertyName("username")]
        public string? Username { get; init; }

        [JsonPropertyName("email")]
        public string? Email { get; init; }

        [JsonPropertyName("firstName")]
        public string? FirstName { get; init; }

        [JsonPropertyName("lastName")]
        public string? LastName { get; init; }

        [JsonPropertyName("enabled")]
        public bool Enabled { get; init; }

        [JsonPropertyName("emailVerified")]
        public bool EmailVerified { get; init; }

        [JsonPropertyName("requiredActions")]
        public List<string>? RequiredActions { get; init; }

        [JsonPropertyName("attributes")]
        public Dictionary<string, string[]>? Attributes { get; init; }
    }

    private sealed class UsuarioActualizacionKeycloakRepresentacion
    {
        [JsonPropertyName("enabled")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? Enabled { get; init; }

        [JsonPropertyName("requiredActions")]
        public string[] RequiredActions { get; init; } = [];

        [JsonPropertyName("attributes")]
        public Dictionary<string, string[]> Attributes { get; init; } = [];
    }

    private sealed class RolRealmKeycloakRepresentacion
    {
        [JsonPropertyName("id")]
        public string? Id { get; init; }

        [JsonPropertyName("name")]
        public string? Name { get; init; }
    }
}
