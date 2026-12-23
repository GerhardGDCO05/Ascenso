using Ascenso.Becas.Domain.Comun;

namespace Ascenso.Becas.Application.Otorgamiento.Puertos;

/// <summary>
/// Cola transaccional de eventos de integración. Los eventos se encolan antes
/// de confirmar el cambio de estado y solo se publican cuando la transacción
/// local confirma.
/// </summary>
public interface IOutboxBeca
{
    Task EncolarAsync(
        IDomainEvent evento,
        int aggregateVersion = 0,
        CancellationToken cancellationToken = default);

    Task EncolarMensajeAsync<TMensaje>(
        TMensaje mensaje,
        CancellationToken cancellationToken = default)
        where TMensaje : class
        => Task.CompletedTask;
}
