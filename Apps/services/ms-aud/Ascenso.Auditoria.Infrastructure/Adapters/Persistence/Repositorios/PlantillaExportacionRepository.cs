using Ascenso.Auditoria.Domain.AuditoriaExterna.Agregados;
using Ascenso.Auditoria.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Repositorios;

/// <summary>
/// Adaptador de PostgreSQL de las plantillas de exportación (HU-36A).
/// </summary>
public sealed class PlantillaExportacionRepository : IPlantillaExportacionRepository
{
    private readonly AuditoriaDbContext _dbContext;

    public PlantillaExportacionRepository(AuditoriaDbContext dbContext)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    }

    public Task<PlantillaExportacionAuditoria?> ObtenerPorIdAsync(Guid id, CancellationToken cancellationToken = default)
        => _dbContext.PlantillasExportacion.SingleOrDefaultAsync(p => p.Id == id, cancellationToken);

    public Task<bool> ExisteActivaConNombreAsync(string nombre, Guid? excluirId, CancellationToken cancellationToken = default)
        => _dbContext.PlantillasExportacion.AsNoTracking().AnyAsync(
            p => p.Activa && p.NombrePlantilla == nombre && (excluirId == null || p.Id != excluirId),
            cancellationToken);

    public async Task<IReadOnlyList<PlantillaExportacionAuditoria>> ListarAsync(bool soloActivas, CancellationToken cancellationToken = default)
        => await _dbContext.PlantillasExportacion.AsNoTracking()
            .Where(p => !soloActivas || p.Activa)
            .ToListAsync(cancellationToken);

    public async Task AgregarAsync(PlantillaExportacionAuditoria plantilla, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(plantilla);

        await _dbContext.PlantillasExportacion.AddAsync(plantilla, cancellationToken);
    }
}
