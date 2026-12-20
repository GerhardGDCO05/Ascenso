using Ascenso.Plataforma.Application.Rbac.DTOs;
using Ascenso.Plataforma.Domain.Interfaces;

namespace Ascenso.Plataforma.Application.Rbac.Consultas.ListarPermisos;

public sealed class ListarPermisosQueryHandler
{
    private readonly IPermisoRepository _permisoRepository;

    public ListarPermisosQueryHandler(IPermisoRepository permisoRepository)
    {
        ArgumentNullException.ThrowIfNull(permisoRepository);
        _permisoRepository = permisoRepository;
    }

    public async Task<IReadOnlyList<PermisoDto>> EjecutarAsync(CancellationToken ct = default)
    {
        var permisos = await _permisoRepository.ListarTodosAsync(ct);

        return permisos
            .OrderBy(p => p.Modulo, StringComparer.Ordinal)
            .ThenBy(p => p.Codigo, StringComparer.Ordinal)
            .Select(RbacMapeador.MapearPermiso)
            .ToArray();
    }
}
