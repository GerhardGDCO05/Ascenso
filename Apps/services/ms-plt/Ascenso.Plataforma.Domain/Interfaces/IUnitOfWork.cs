namespace Ascenso.Plataforma.Domain.Interfaces;

/// <summary>
/// Unidad de trabajo transaccional para confirmar cambios en el contexto de plataforma.
/// </summary>
public interface IUnitOfWork
{
    Task<int> GuardarCambiosAsync(CancellationToken cancellationToken = default);

    Task EjecutarEnTransaccionAsync(
        Func<CancellationToken, Task> operacion,
        CancellationToken cancellationToken = default)
        => operacion(cancellationToken);
}
