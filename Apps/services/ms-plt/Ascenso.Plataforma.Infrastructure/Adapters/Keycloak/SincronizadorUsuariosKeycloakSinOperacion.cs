using Ascenso.Plataforma.Domain.Interfaces;

namespace Ascenso.Plataforma.Infrastructure.Adapters.Keycloak;

/// <summary>
/// Implementación nula utilizada cuando la sincronización HTTP hacia Keycloak Admin está deshabilitada.
/// </summary>
internal sealed class SincronizadorUsuariosKeycloakSinOperacion : ISincronizadorUsuariosKeycloak
{
    public Task<ResultadoUsuarioKeycloak> CrearUsuarioAsync(
        SolicitudCreacionUsuarioKeycloak solicitud,
        CancellationToken ct = default)
        => Task.FromResult(new ResultadoUsuarioKeycloak(string.Empty));

    public Task ActualizarUsuarioAsync(
        SolicitudActualizacionUsuarioKeycloak solicitud,
        CancellationToken ct = default)
        => Task.CompletedTask;

    public Task DesactivarUsuarioAsync(
        string? keycloakSubjectId,
        string email,
        CancellationToken ct = default)
        => Task.CompletedTask;

    public Task ActivarUsuarioAsync(
        string? keycloakSubjectId,
        string email,
        CancellationToken ct = default)
        => Task.CompletedTask;

    public Task<ResultadoAsignacionRolExterno> AsignarRolRealmPorPostulanteIdAsync(
        Guid postulanteId,
        string codigoRol,
        CancellationToken ct = default)
        => Task.FromResult(ResultadoAsignacionRolExterno.YaTeniaRol);
}
