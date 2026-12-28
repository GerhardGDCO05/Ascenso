using Ascenso.Plataforma.Domain.Comunicaciones.Entidades;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;
using Ascenso.Plataforma.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Plataforma.Infrastructure.Persistence.Repositorios;

internal sealed class PlazoVigiladoRepository : IPlazoVigiladoRepository
{
    private readonly PlataformaDbContext _dbContext;

    public PlazoVigiladoRepository(PlataformaDbContext dbContext)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        _dbContext = dbContext;
    }

    public Task BloquearRevisionSuspensionAsync(Guid suspensionId, CancellationToken ct = default)
    {
        if (_dbContext.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("El bloqueo de revisión requiere una transacción activa.");
        }

        return _dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({suspensionId.ToString("D")}, 21))", ct);
    }

    public Task<bool> ExisteAsync(
        TipoPlazoVencimiento tipoPlazo,
        Guid referenciaId,
        Guid usuarioDestinatarioId,
        CancellationToken ct = default)
        => _dbContext.PlazosVigilados
            .AsNoTracking()
            .AnyAsync(
                p => p.TipoPlazo == tipoPlazo
                    && p.ReferenciaId == referenciaId
                    && p.UsuarioDestinatarioId == usuarioDestinatarioId,
                ct);

    public Task<PlazoVigilado?> ObtenerPorClaveAsync(
        TipoPlazoVencimiento tipoPlazo,
        Guid referenciaId,
        Guid usuarioDestinatarioId,
        CancellationToken ct = default)
        => _dbContext.PlazosVigilados
            .FirstOrDefaultAsync(
                p => p.TipoPlazo == tipoPlazo
                    && p.ReferenciaId == referenciaId
                    && p.UsuarioDestinatarioId == usuarioDestinatarioId,
                ct);

    public async Task<IReadOnlyList<PlazoVigilado>> ListarPendientesVigentesAsync(
        TipoPlazoVencimiento tipoPlazo,
        DateOnly fechaDesde,
        CancellationToken ct = default)
        => await _dbContext.PlazosVigilados
            .AsNoTracking()
            .Where(p => p.TipoPlazo == tipoPlazo
                && !p.Cumplido
                && p.FechaLimite >= fechaDesde)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<PlazoVigilado>> ListarPendientesPorBecaYPeriodoAsync(
        Guid becaId,
        Guid periodoAcademicoId,
        CancellationToken ct = default)
        => await _dbContext.PlazosVigilados
            .Where(p => p.TipoPlazo == TipoPlazoVencimiento.EntregaReporteAcademico
                && !p.Cumplido
                && p.BecaId == becaId
                && p.PeriodoAcademicoId == periodoAcademicoId)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<PlazoVigilado>> ListarPendientesPorReferenciaAsync(
        TipoPlazoVencimiento tipoPlazo,
        Guid referenciaId,
        CancellationToken ct = default)
        => await _dbContext.PlazosVigilados
            .Where(p => p.TipoPlazo == tipoPlazo
                && !p.Cumplido
                && p.ReferenciaId == referenciaId)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<PlazoVigilado>> ListarPendientesPorBecaAsync(
        Guid becaId,
        CancellationToken ct = default)
        => await _dbContext.PlazosVigilados
            .Where(p => !p.Cumplido && p.BecaId == becaId)
            .ToListAsync(ct);

    public async Task AgregarAsync(PlazoVigilado plazo, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(plazo);
        await _dbContext.PlazosVigilados.AddAsync(plazo, ct);
    }
}
