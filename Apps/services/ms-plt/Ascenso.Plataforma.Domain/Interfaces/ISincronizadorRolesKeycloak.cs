namespace Ascenso.Plataforma.Domain.Interfaces;

/// <summary>
/// Datos necesarios para sincronizar un rol y su matriz de permisos con Keycloak.
/// </summary>
public sealed record SolicitudSincronizacionRolKeycloak(
    string CodigoRol,
    string NombreRol,
    string Descripcion,
    bool Exige2FA,
    IReadOnlyList<string> PermisosCodigos,
    bool RequiereRevocacionSesiones);

/// <summary>
/// Puerto saliente hacia Keycloak Admin API para propagar cambios de roles, permisos y sesiones.
/// </summary>
public interface ISincronizadorRolesKeycloak
{
    Task SincronizarRolAsync(SolicitudSincronizacionRolKeycloak solicitud, CancellationToken ct = default);

    Task EliminarRolAsync(string codigoRol, CancellationToken ct = default);
}
