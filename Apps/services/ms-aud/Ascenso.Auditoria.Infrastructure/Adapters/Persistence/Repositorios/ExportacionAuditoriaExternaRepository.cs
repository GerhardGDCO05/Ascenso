using Ascenso.Auditoria.Domain.AuditoriaExterna.Agregados;
using Ascenso.Auditoria.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Repositorios;

/// <summary>
/// Adaptador de PostgreSQL de las constancias de paquetes de auditoría externa (HU-36B).
/// </summary>
public sealed class ExportacionAuditoriaExternaRepository : IExportacionAuditoriaExternaRepository
{
    private readonly AuditoriaDbContext _dbContext;

    public ExportacionAuditoriaExternaRepository(AuditoriaDbContext dbContext)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    }

    public Task<ExportacionAuditoriaExterna?> ObtenerPorIdAsync(Guid id, CancellationToken cancellationToken = default)
        => _dbContext.ExportacionesAuditoriaExterna.AsNoTracking().SingleOrDefaultAsync(e => e.Id == id, cancellationToken);

    public async Task AgregarAsync(ExportacionAuditoriaExterna exportacion, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(exportacion);

        await _dbContext.ExportacionesAuditoriaExterna.AddAsync(exportacion, cancellationToken);
    }
}
