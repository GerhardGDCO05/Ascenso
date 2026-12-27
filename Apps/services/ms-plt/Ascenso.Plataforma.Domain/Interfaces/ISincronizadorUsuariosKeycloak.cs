namespace Ascenso.Plataforma.Domain.Interfaces;

/// <summary>
/// Datos requeridos para aprovisionar un usuario interno en Keycloak con roles, alcance y política 2FA.
/// </summary>
public sealed record SolicitudCreacionUsuarioKeycloak(
    Guid UsuarioPlataformaId,
    string Email,
    string Nombres,
    string Apellidos,
    bool Requiere2FA,
    IReadOnlyList<string> RolesCodigos,
    IReadOnlyList<Guid> ProgramaIds);

/// <summary>
/// Datos requeridos para actualizar roles, alcance (<c>programa_ids</c>), 2FA y sesiones en Keycloak.
/// </summary>
public sealed record SolicitudActualizacionUsuarioKeycloak(
    string? KeycloakSubjectId,
    string Email,
    bool Requiere2FA,
    IReadOnlyList<string> RolesCodigos,
    IReadOnlyList<Guid> ProgramaIds,
    bool RequiereRevocacionSesiones);

/// <summary>
/// Respuesta tras aprovisionar un usuario en Keycloak Admin API.
/// </summary>
public sealed record ResultadoUsuarioKeycloak(string KeycloakSubjectId);

/// <summary>
/// Resultado de una asignación aditiva de rol de realm por identificador de postulante en Keycloak.
/// </summary>
public enum ResultadoAsignacionRolExterno
{
    Asignado = 0,
    YaTeniaRol = 1,
    UsuarioNoEncontrado = 2
}

/// <summary>
/// Puerto saliente hacia Keycloak Admin API para gestionar el ciclo de vida y atributos de usuarios internos.
/// </summary>
public interface ISincronizadorUsuariosKeycloak
{
    Task<ResultadoUsuarioKeycloak> CrearUsuarioAsync(
        SolicitudCreacionUsuarioKeycloak solicitud,
        CancellationToken ct = default);

    Task ActualizarUsuarioAsync(
        SolicitudActualizacionUsuarioKeycloak solicitud,
        CancellationToken ct = default);

    Task DesactivarUsuarioAsync(
        string? keycloakSubjectId,
        string email,
        CancellationToken ct = default);

    Task ActivarUsuarioAsync(
        string? keycloakSubjectId,
        string email,
        CancellationToken ct = default);

    Task<ResultadoAsignacionRolExterno> AsignarRolRealmPorPostulanteIdAsync(
        Guid postulanteId,
        string codigoRol,
        CancellationToken ct = default);
}
