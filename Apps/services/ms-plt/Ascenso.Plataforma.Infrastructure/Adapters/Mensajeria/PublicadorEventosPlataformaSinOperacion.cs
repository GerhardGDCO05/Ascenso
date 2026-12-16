using Ascenso.Plataforma.Domain.Identidad.Eventos;
using Ascenso.Plataforma.Domain.Interfaces;
using Ascenso.Plataforma.Domain.Rbac.Eventos;

namespace Ascenso.Plataforma.Infrastructure.Adapters.Mensajeria;

/// <summary>
/// Implementación nula utilizada cuando el bus de mensajería está deshabilitado en el entorno.
/// </summary>
internal sealed class PublicadorEventosPlataformaSinOperacion : IPublicadorEventosPlataforma
{
    public Task PublicarRolPermisosActualizadoAsync(
        RolPermisosActualizadoEvento evento,
        CancellationToken ct = default)
        => Task.CompletedTask;

    public Task PublicarUsuarioInternoCreadoAsync(
        UsuarioInternoCreadoEvento evento,
        CancellationToken ct = default)
        => Task.CompletedTask;

    public Task PublicarUsuarioInternoRolesActualizadosAsync(
        UsuarioInternoRolesActualizadosEvento evento,
        CancellationToken ct = default)
        => Task.CompletedTask;

    public Task PublicarUsuarioInternoDesactivadoAsync(
        UsuarioInternoDesactivadoEvento evento,
        CancellationToken ct = default)
        => Task.CompletedTask;
}
