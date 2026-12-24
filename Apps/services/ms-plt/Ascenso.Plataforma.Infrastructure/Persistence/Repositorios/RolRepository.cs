using Ascenso.Plataforma.Domain.Interfaces;
using Ascenso.Plataforma.Domain.Rbac.Agregados;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Plataforma.Infrastructure.Persistence.Repositorios;

internal sealed class RolRepository : IRolRepository
{
    private readonly PlataformaDbContext _dbContext;

    public RolRepository(PlataformaDbContext dbContext)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<Rol>> ListarTodosAsync(CancellationToken ct = default)
        => await _dbContext.Roles
            .AsNoTracking()
            .Include(r => r.Permisos)
            .OrderByDescending(r => r.EsSistema)
            .ThenBy(r => r.Codigo)
            .ToListAsync(ct);

    public Task<Rol?> ObtenerPorIdAsync(Guid rolId, CancellationToken ct = default)
        => _dbContext.Roles
            .Include(r => r.Permisos)
            .FirstOrDefaultAsync(r => r.Id == rolId, ct);

    public Task<Rol?> ObtenerPorCodigoAsync(string codigo, CancellationToken ct = default)
    {
        var codigoNormalizado = Rol.NormalizarCodigo(codigo);

        return _dbContext.Roles
            .Include(r => r.Permisos)
            .FirstOrDefaultAsync(r => r.Codigo == codigoNormalizado, ct);
    }

    public Task<bool> ExisteConCodigoAsync(string codigo, Guid? excluirRolId = null, CancellationToken ct = default)
    {
        var codigoNormalizado = Rol.NormalizarCodigo(codigo);

        return _dbContext.Roles
            .AsNoTracking()
            .AnyAsync(
                r => r.Codigo == codigoNormalizado
                    && (!excluirRolId.HasValue || r.Id != excluirRolId.Value),
                ct);
    }

    public Task<bool> ExisteConNombreNormalizadoAsync(
        string nombreNormalizado,
        Guid? excluirRolId = null,
        CancellationToken ct = default)
        => _dbContext.Roles
            .AsNoTracking()
            .AnyAsync(
                r => r.NombreNormalizado == nombreNormalizado
                    && (!excluirRolId.HasValue || r.Id != excluirRolId.Value),
                ct);

    public Task<bool> TieneUsuariosAsignadosAsync(Guid rolId, CancellationToken ct = default)
        => _dbContext.AsignacionesRoles
            .AsNoTracking()
            .AnyAsync(a => a.RolId == rolId, ct);

    public async Task AgregarAsync(Rol rol, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(rol);
        await _dbContext.Roles.AddAsync(rol, ct);
    }

    public void Eliminar(Rol rol)
    {
        ArgumentNullException.ThrowIfNull(rol);
        _dbContext.Roles.Remove(rol);
    }
}
