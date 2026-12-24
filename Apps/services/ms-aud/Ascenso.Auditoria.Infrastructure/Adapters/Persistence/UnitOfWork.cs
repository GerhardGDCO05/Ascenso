using Ascenso.Auditoria.Domain.Interfaces;

namespace Ascenso.Auditoria.Infrastructure.Adapters.Persistence;

/// <summary>
/// Ejecuta una operación dentro de una transacción de PostgreSQL y guarda
/// los cambios al terminar. Si algo falla, la transacción se revierte.
/// </summary>
public sealed class UnitOfWork : IUnitOfWork
{
    private readonly AuditoriaDbContext _dbContext;

    public UnitOfWork(AuditoriaDbContext dbContext)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    }

    public async Task EjecutarEnTransaccionAsync(
        Func<CancellationToken, Task> operacion,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operacion);

        await using var transaccion = await _dbContext.Database.BeginTransactionAsync(cancellationToken);

        await operacion(cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaccion.CommitAsync(cancellationToken);
    }
}
