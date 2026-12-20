using Ascenso.Plataforma.Domain.Interfaces;
using Ascenso.Plataforma.Domain.Rbac.Entidades;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Plataforma.Infrastructure.Persistence.Repositorios;

internal sealed class PermisoRepository : IPermisoRepository
{
    private readonly PlataformaDbContext _dbContext;

    public PermisoRepository(PlataformaDbContext dbContext)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<Permiso>> ListarTodosAsync(CancellationToken ct = default)
        => await _dbContext.Permisos
            .AsNoTracking()
            .OrderBy(p => p.Modulo)
            .ThenBy(p => p.Codigo)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Permiso>> ObtenerPorCodigosAsync(
        IReadOnlyCollection<string> codigos,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(codigos);

        var codigosLimpios = codigos
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Select(c => c.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        if (codigosLimpios.Length == 0)
        {
            return [];
        }

        return await _dbContext.Permisos
            .Where(p => codigosLimpios.Contains(p.Codigo))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<string>> ListarCodigosSensiblesAsync(CancellationToken ct = default)
        => await _dbContext.Permisos
            .AsNoTracking()
            .Where(p => p.EsSensible)
            .Select(p => p.Codigo)
            .OrderBy(c => c)
            .ToListAsync(ct);
}
