using Ascenso.Auditoria.Domain.Interfaces;
using Ascenso.Auditoria.Domain.Reportes.Agregados;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Repositorios;

/// <summary>
/// Adaptador de PostgreSQL de la proyección de reportería. Solo consulta y agrega.
/// </summary>
public sealed class HechoReporteRepository : IHechoReporteRepository
{
    private readonly AuditoriaDbContext _dbContext;

    public HechoReporteRepository(AuditoriaDbContext dbContext)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    }

    public Task<bool> ExistePorEventoOrigenAsync(Guid eventoOrigenId, CancellationToken cancellationToken = default)
        => _dbContext.HechosReporte.AsNoTracking().AnyAsync(h => h.EventoOrigenId == eventoOrigenId, cancellationToken);

    public async Task AgregarAsync(HechoReporteInstitucional hecho, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(hecho);

        await _dbContext.HechosReporte.AddAsync(hecho, cancellationToken);
    }
}
