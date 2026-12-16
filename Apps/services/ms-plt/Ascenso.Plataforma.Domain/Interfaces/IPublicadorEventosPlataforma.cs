using Ascenso.Plataforma.Domain.Identidad.Eventos;
using Ascenso.Plataforma.Domain.Rbac.Eventos;

namespace Ascenso.Plataforma.Domain.Interfaces;

/// <summary>
/// Puerto saliente para publicar eventos de integración de plataforma hacia el bus de mensajería.
/// </summary>
public interface IPublicadorEventosPlataforma
{
    Task PublicarRolPermisosActualizadoAsync(RolPermisosActualizadoEvento evento, CancellationToken ct = default);

    Task PublicarUsuarioInternoCreadoAsync(UsuarioInternoCreadoEvento evento, CancellationToken ct = default);

    Task PublicarUsuarioInternoRolesActualizadosAsync(
        UsuarioInternoRolesActualizadosEvento evento,
        CancellationToken ct = default);

    Task PublicarUsuarioInternoDesactivadoAsync(UsuarioInternoDesactivadoEvento evento, CancellationToken ct = default);
}
