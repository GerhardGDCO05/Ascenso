using Ascenso.Plataforma.Application.Comunicaciones.Interfaces;

namespace Ascenso.Plataforma.Infrastructure.Adapters.Keycloak;

/// <summary>
/// Implementación local cuando Keycloak Admin está deshabilitado: no conoce usuarios externos,
/// por lo que la bandeja usa el identificador del postulante y el correo se marca sin destinatario.
/// </summary>
internal sealed class ResolvedorUsuarioPostulanteSinOperacion : IResolvedorUsuarioPostulante
{
    public Task<UsuarioPostulanteResuelto?> ResolverPorPostulanteIdAsync(
        Guid postulanteId,
        CancellationToken ct = default) =>
        Task.FromResult<UsuarioPostulanteResuelto?>(null);

    public Task<UsuarioPostulanteResuelto?> ResolverPorUsuarioIdAsync(
        Guid usuarioId,
        CancellationToken ct = default) =>
        Task.FromResult<UsuarioPostulanteResuelto?>(null);

    public Task<ResultadoVinculacionPostulante> VincularPostulanteIdAsync(
        Guid usuarioId,
        Guid postulanteId,
        CancellationToken ct = default) =>
        Task.FromResult(ResultadoVinculacionPostulante.SinProveedorIdentidad);
}
