using Ascenso.Plataforma.Domain.Comunicaciones.Entidades;
using Ascenso.Plataforma.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Plataforma.Infrastructure.Persistence.Repositorios;

internal sealed class EventoIntegracionProcesadoRepository : IEventoIntegracionProcesadoRepository
{
    private const string TipoEventoSuspensionBeca = "DesembolsosBecaSuspendidos";
    private const string TipoEventoRevocacionBeca = "BecaRevocadaDefinitivamente";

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

    public Task<bool> ExistePorCorrelacionCicloVidaBecaAsync(
        Guid correlationId,
        Guid becaId,
        string claveDeduplicacionCorrelacion,
        CancellationToken ct = default)
        => _dbContext.EventosIntegracionProcesados
            .AsNoTracking()
            .AnyAsync(
                e => e.ClaveDeduplicacionCorrelacion == claveDeduplicacionCorrelacion
                    || (e.CorrelacionId == correlationId
                        && e.BecaId == becaId
                        && (e.TipoEvento == TipoEventoSuspensionBeca
                            || e.TipoEvento == TipoEventoRevocacionBeca)),
                ct);

    public Task<bool> ExistePorClaveAsync(string clave, CancellationToken ct = default)
        => _dbContext.EventosIntegracionProcesados.AsNoTracking()
            .AnyAsync(e => e.ClaveDeduplicacionCorrelacion == clave, ct);

    public async Task AgregarAsync(EventoIntegracionProcesado evento, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(evento);
        await _dbContext.EventosIntegracionProcesados.AddAsync(evento, ct);
    }
}
