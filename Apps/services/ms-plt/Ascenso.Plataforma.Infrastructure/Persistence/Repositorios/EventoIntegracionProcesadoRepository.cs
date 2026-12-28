using Ascenso.Plataforma.Domain.Comunicaciones.Entidades;
using Ascenso.Plataforma.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Plataforma.Infrastructure.Persistence.Repositorios;

internal sealed class EventoIntegracionProcesadoRepository : IEventoIntegracionProcesadoRepository
{
    private readonly PlataformaDbContext _dbContext;

    public EventoIntegracionProcesadoRepository(PlataformaDbContext dbContext)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        _dbContext = dbContext;
    }

    public Task<bool> ExistePorEventIdAsync(Guid eventId, CancellationToken ct = default)
        => _dbContext.EventosIntegracionProcesados
            .AsNoTracking()
            .AnyAsync(e => e.Id == eventId, ct);

    public async Task<bool> ExisteAvisoCicloVidaBajoBloqueoAsync(string clave, CancellationToken ct = default)
    {
        if (_dbContext.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("La deduplicación del aviso requiere una transacción activa.");
        }

        await _dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({clave}, 25))", ct);
        return await ExistePorClaveAsync(clave, ct);
    }

    public Task<bool> ExistePorClaveAsync(string clave, CancellationToken ct = default)
        => _dbContext.EventosIntegracionProcesados.AsNoTracking()
            .AnyAsync(e => e.ClaveDeduplicacionCorrelacion == clave, ct);

    public async Task AgregarAsync(EventoIntegracionProcesado evento, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(evento);
        await _dbContext.EventosIntegracionProcesados.AddAsync(evento, ct);
    }
}
