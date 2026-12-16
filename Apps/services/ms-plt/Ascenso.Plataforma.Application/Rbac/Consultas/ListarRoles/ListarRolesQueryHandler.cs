using Ascenso.Plataforma.Application.Rbac.DTOs;
using Ascenso.Plataforma.Domain.Interfaces;

namespace Ascenso.Plataforma.Application.Rbac.Consultas.ListarRoles;

public sealed class ListarRolesQueryHandler
{
    private readonly IRolRepository _rolRepository;

    public ListarRolesQueryHandler(IRolRepository rolRepository)
    {
        ArgumentNullException.ThrowIfNull(rolRepository);
        _rolRepository = rolRepository;
    }

    public async Task<IReadOnlyList<RolResumenDto>> EjecutarAsync(CancellationToken ct = default)
    {
        var roles = await _rolRepository.ListarTodosAsync(ct);

        return roles
            .OrderByDescending(r => r.EsSistema)
            .ThenBy(r => r.Codigo, StringComparer.Ordinal)
            .Select(RbacMapeador.MapearRolResumen)
            .ToArray();
    }
}
