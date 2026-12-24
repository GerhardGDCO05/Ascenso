using Ascenso.Plataforma.Domain.Rbac.Agregados;

namespace Ascenso.Plataforma.Domain.Interfaces;

/// <summary>
/// Puerto de persistencia para el agregado <see cref="Rol"/>.
/// </summary>
public interface IRolRepository
{
    Task<IReadOnlyList<Rol>> ListarTodosAsync(CancellationToken ct = default);

    Task<Rol?> ObtenerPorIdAsync(Guid rolId, CancellationToken ct = default);

    Task<Rol?> ObtenerPorCodigoAsync(string codigo, CancellationToken ct = default);

    Task<bool> ExisteConCodigoAsync(string codigo, Guid? excluirRolId = null, CancellationToken ct = default);

    Task<bool> ExisteConNombreNormalizadoAsync(
        string nombreNormalizado,
        Guid? excluirRolId = null,
        CancellationToken ct = default);

    Task<bool> TieneUsuariosAsignadosAsync(Guid rolId, CancellationToken ct = default);

    Task AgregarAsync(Rol rol, CancellationToken ct = default);

    void Eliminar(Rol rol);
}
