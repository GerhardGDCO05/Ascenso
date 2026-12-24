using Ascenso.Becas.Domain.Enums;
using Ascenso.Becas.Domain.Pausas.Agregados;
using Ascenso.Becas.Domain.Ports;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Becas.Infrastructure.Adapters.Persistence.Repositorios;

public sealed class PausaAplazamientoRepository : IPausaAplazamientoRepository
{
    private readonly BecasDbContext _contexto;

    public PausaAplazamientoRepository(BecasDbContext contexto)
        => _contexto = contexto ?? throw new ArgumentNullException(nameof(contexto));

    public Task<PausaAplazamiento?> ObtenerParaConsultaAsync(Guid pausaId,
        CancellationToken cancellationToken = default)
        => _contexto.PausasAplazamientos.AsNoTracking().SingleOrDefaultAsync(
            pausa => pausa.Id == pausaId, cancellationToken);

    public async Task<PausaAplazamiento?> ObtenerParaActualizarAsync(
        Guid pausaId, CancellationToken cancellationToken = default)
    {
        if (_contexto.Database.CurrentTransaction is null)
            throw new InvalidOperationException(
                "La pausa requiere una transacción activa para bloquearla.");
        await _contexto.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM becas.pausa_aplazamiento WHERE id = {pausaId} FOR UPDATE",
            cancellationToken);
        return await _contexto.PausasAplazamientos.SingleOrDefaultAsync(
            pausa => pausa.Id == pausaId, cancellationToken);
    }

    public Task<bool> ExisteAbiertaPorBecaAsync(Guid becaId,
        CancellationToken cancellationToken = default)
        => _contexto.PausasAplazamientos.AsNoTracking().AnyAsync(
            pausa => pausa.BecaId == becaId
                && (pausa.Estado == EstadoPausa.Solicitada
                    || pausa.Estado == EstadoPausa.EnRevision
                    || pausa.Estado == EstadoPausa.AprobadaActiva),
            cancellationToken);

    public async Task AgregarAsync(PausaAplazamiento pausa,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(pausa);
        await _contexto.PausasAplazamientos.AddAsync(pausa, cancellationToken);
    }
}
