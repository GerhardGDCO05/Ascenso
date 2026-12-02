namespace Ascenso.Auditoria.Domain.Interfaces;

/// <summary>
/// Unidad de trabajo transaccional de MS-AUD.
/// </summary>
public interface IUnitOfWork
{
    /// <summary>
    /// Ejecuta la operación dentro de una transacción y confirma los cambios al terminar.
    /// </summary>
    Task EjecutarEnTransaccionAsync(
        Func<CancellationToken, Task> operacion,
        CancellationToken cancellationToken = default);
}
