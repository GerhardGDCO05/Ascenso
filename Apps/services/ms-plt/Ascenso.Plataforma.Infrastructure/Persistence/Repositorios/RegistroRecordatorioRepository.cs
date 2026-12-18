using Ascenso.Plataforma.Domain.Comunicaciones.Entidades;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;
using Ascenso.Plataforma.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Plataforma.Infrastructure.Persistence.Repositorios;

internal sealed class RegistroRecordatorioRepository : IRegistroRecordatorioRepository
{
    private readonly PlataformaDbContext _dbContext;

    public RegistroRecordatorioRepository(PlataformaDbContext dbContext)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        _dbContext = dbContext;
    }

    public Task<bool> ExisteAsync(
        TipoPlazoVencimiento tipoPlazo,
        Guid referenciaId,
        Guid usuarioDestinatarioId,
        int diasAnticipacion,
        CancellationToken ct = default)
        => _dbContext.RegistrosRecordatorio
            .AsNoTracking()
            .AnyAsync(
                r => r.TipoPlazo == tipoPlazo
                    && r.ReferenciaId == referenciaId
                    && r.UsuarioDestinatarioId == usuarioDestinatarioId
                    && r.DiasAnticipacion == diasAnticipacion,
                ct);

    public async Task AgregarAsync(RegistroRecordatorio registro, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(registro);
        await _dbContext.RegistrosRecordatorio.AddAsync(registro, ct);
    }
}
