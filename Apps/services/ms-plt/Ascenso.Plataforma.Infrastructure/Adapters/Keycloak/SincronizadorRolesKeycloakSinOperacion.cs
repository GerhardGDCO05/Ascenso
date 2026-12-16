using Ascenso.Plataforma.Domain.Interfaces;

namespace Ascenso.Plataforma.Infrastructure.Adapters.Keycloak;

/// <summary>
/// Implementación nula utilizada cuando la sincronización HTTP hacia Keycloak Admin está deshabilitada.
/// </summary>
internal sealed class SincronizadorRolesKeycloakSinOperacion : ISincronizadorRolesKeycloak
{
    public Task SincronizarRolAsync(SolicitudSincronizacionRolKeycloak solicitud, CancellationToken ct = default)
        => Task.CompletedTask;

    public Task EliminarRolAsync(string codigoRol, CancellationToken ct = default)
        => Task.CompletedTask;
}
