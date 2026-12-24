using Ascenso.Auditoria.Domain.Auditoria.Agregados;
using Ascenso.Auditoria.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Repositorios;

/// <summary>
/// Adaptador de PostgreSQL para la bitácora. Solo lee y agrega eslabones.
/// </summary>
public sealed class RegistroAuditoriaRepository : IRegistroAuditoriaRepository
{
    /// <summary>
    /// Clave del bloqueo consultivo que serializa la cadena (C1). Es un número
    /// arbitrario y fijo que solo usa MS-AUD.
    /// </summary>
    public const long ClaveBloqueoCadena = 350_035;

    private readonly AuditoriaDbContext _dbContext;

    public RegistroAuditoriaRepository(AuditoriaDbContext dbContext)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    }

    public async Task BloquearCadenaAsync(CancellationToken cancellationToken = default)
    {
        if (_dbContext.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("El bloqueo de la cadena exige una transacción activa.");
        }

        // Se libera solo al confirmar o revertir la transacción.
        await _dbContext.Database.ExecuteSqlAsync(
            $"SELECT pg_advisory_xact_lock({ClaveBloqueoCadena})",
            cancellationToken);
    }

    public Task<RegistroAuditoria?> ObtenerUltimoEslabonAsync(CancellationToken cancellationToken = default)
        => _dbContext.RegistrosAuditoria
            .AsNoTracking()
            .OrderByDescending(registro => registro.Secuencia)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<bool> ExistePorEventoOrigenAsync(Guid eventoOrigenId, CancellationToken cancellationToken = default)
        => _dbContext.RegistrosAuditoria
            .AsNoTracking()
            .AnyAsync(registro => registro.EventoOrigenId == eventoOrigenId, cancellationToken);

    public async Task AgregarAsync(RegistroAuditoria registro, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(registro);

        await _dbContext.RegistrosAuditoria.AddAsync(registro, cancellationToken);
    }
}
