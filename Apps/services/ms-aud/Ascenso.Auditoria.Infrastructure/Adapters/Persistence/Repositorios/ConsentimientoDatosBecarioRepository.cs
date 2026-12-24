using Ascenso.Auditoria.Domain.Consentimientos.Agregados;
using Ascenso.Auditoria.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Repositorios;

/// <summary>
/// Adaptador de PostgreSQL de los consentimientos de datos individuales (RF-33).
/// </summary>
public sealed class ConsentimientoDatosBecarioRepository : IConsentimientoDatosBecarioRepository
{
    private readonly AuditoriaDbContext _dbContext;

    public ConsentimientoDatosBecarioRepository(AuditoriaDbContext dbContext)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    }

    public Task<ConsentimientoDatosBecario?> ObtenerPorIdAsync(Guid id, CancellationToken cancellationToken = default)
        => _dbContext.ConsentimientosDatosBecario.SingleOrDefaultAsync(c => c.Id == id, cancellationToken);

    public Task<bool> ExisteVigenteAsync(Guid becaId, Guid donanteId, CancellationToken cancellationToken = default)
        => _dbContext.ConsentimientosDatosBecario.AsNoTracking().AnyAsync(
            c => c.BecaId == becaId && c.DonanteId == donanteId && c.PermiteDatosIndividuales && !c.Revocado,
            cancellationToken);

    public async Task<IReadOnlyList<ConsentimientoDatosBecario>> ListarPorPostulanteAsync(
        Guid postulanteEstudianteId,
        CancellationToken cancellationToken = default)
        => await _dbContext.ConsentimientosDatosBecario.AsNoTracking()
            .Where(c => c.PostulanteEstudianteId == postulanteEstudianteId)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlySet<Guid>> ObtenerBecasConConsentimientoVigenteAsync(
        Guid donanteId,
        CancellationToken cancellationToken = default)
        => (await _dbContext.ConsentimientosDatosBecario.AsNoTracking()
            .Where(c => c.DonanteId == donanteId && c.PermiteDatosIndividuales && !c.Revocado)
            .Select(c => c.BecaId)
            .ToListAsync(cancellationToken)).ToHashSet();

    public async Task AgregarAsync(ConsentimientoDatosBecario consentimiento, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(consentimiento);

        await _dbContext.ConsentimientosDatosBecario.AddAsync(consentimiento, cancellationToken);
    }
}
