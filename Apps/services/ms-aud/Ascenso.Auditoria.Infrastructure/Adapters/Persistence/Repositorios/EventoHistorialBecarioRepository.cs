using Ascenso.Auditoria.Domain.Historial.Agregados;
using Ascenso.Auditoria.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Repositorios;

/// <summary>
/// Adaptador de PostgreSQL del historial del becario. Solo consulta y agrega hechos.
/// </summary>
public sealed class EventoHistorialBecarioRepository : IEventoHistorialBecarioRepository
{
    private readonly AuditoriaDbContext _dbContext;

    public EventoHistorialBecarioRepository(AuditoriaDbContext dbContext)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    }

    public Task<bool> ExistePorEventoOrigenAsync(Guid eventoOrigenId, CancellationToken cancellationToken = default)
        => _dbContext.EventosHistorialBecario
            .AsNoTracking()
            .AnyAsync(e => e.EventoOrigenId == eventoOrigenId, cancellationToken);

    public async Task AgregarAsync(EventoHistorialBecario evento, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(evento);

        await _dbContext.EventosHistorialBecario.AddAsync(evento, cancellationToken);
    }
}
