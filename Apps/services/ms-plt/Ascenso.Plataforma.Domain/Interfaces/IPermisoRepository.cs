using Ascenso.Plataforma.Domain.Rbac.Entidades;

namespace Ascenso.Plataforma.Domain.Interfaces;

/// <summary>
/// Puerto de consulta del catálogo oficial de permisos atómicos en MS-PLT.
/// </summary>
public interface IPermisoRepository
{
    Task<IReadOnlyList<Permiso>> ListarTodosAsync(CancellationToken ct = default);

    Task<IReadOnlyList<Permiso>> ObtenerPorCodigosAsync(
        IReadOnlyCollection<string> codigos,
        CancellationToken ct = default);

    Task<IReadOnlyList<string>> ListarCodigosSensiblesAsync(CancellationToken ct = default);
}
