using Ascenso.Auditoria.Domain.Interfaces;
using Ascenso.Auditoria.Domain.Reportes.Agregados;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Repositorios;

/// <summary>
/// Adaptador de PostgreSQL de las constancias de exportación (HU-33B). Solo consulta y agrega.
/// </summary>
public sealed class ExportacionReporteRepository : IExportacionReporteRepository
{
    private readonly AuditoriaDbContext _dbContext;

    public ExportacionReporteRepository(AuditoriaDbContext dbContext)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    }

    public Task<ExportacionReporteImpacto?> ObtenerPorIdAsync(Guid id, CancellationToken cancellationToken = default)
        => _dbContext.ExportacionesReporteImpacto.AsNoTracking().SingleOrDefaultAsync(e => e.Id == id, cancellationToken);

    public async Task AgregarAsync(ExportacionReporteImpacto exportacion, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(exportacion);

        await _dbContext.ExportacionesReporteImpacto.AddAsync(exportacion, cancellationToken);
    }
}
