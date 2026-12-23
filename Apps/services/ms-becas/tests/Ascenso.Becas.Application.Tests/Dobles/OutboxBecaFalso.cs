using Ascenso.Becas.Application.Otorgamiento.Puertos;
using Ascenso.Becas.Domain.Comun;

namespace Ascenso.Becas.Application.Tests.Dobles;

/// <summary>
/// Outbox simulado. Los eventos permanecen pendientes hasta que la unidad de
/// trabajo confirma y se descartan si la transacción se revierte.
/// </summary>
public sealed class OutboxBecaFalso : IOutboxBeca
{
    private readonly List<IDomainEvent> _pendientes = [];
    private readonly List<object> _mensajesPendientes = [];

    public IReadOnlyList<IDomainEvent> Pendientes => _pendientes;

    public List<IDomainEvent> Confirmados { get; } = [];

    public IReadOnlyList<object> MensajesPendientes => _mensajesPendientes;

    public List<object> MensajesConfirmados { get; } = [];

    public bool Descartado { get; private set; }

    public Task EncolarAsync(
        IDomainEvent evento,
        int aggregateVersion = 0,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(evento);
        cancellationToken.ThrowIfCancellationRequested();
        _pendientes.Add(evento);
        return Task.CompletedTask;
    }

    public Task EncolarMensajeAsync<TMensaje>(
        TMensaje mensaje,
        CancellationToken cancellationToken = default)
        where TMensaje : class
    {
        ArgumentNullException.ThrowIfNull(mensaje);
        cancellationToken.ThrowIfCancellationRequested();
        _mensajesPendientes.Add(mensaje);
        return Task.CompletedTask;
    }

    public void Confirmar()
    {
        Confirmados.AddRange(_pendientes);
        _pendientes.Clear();
        MensajesConfirmados.AddRange(_mensajesPendientes);
        _mensajesPendientes.Clear();
    }

    public void Descartar()
    {
        _pendientes.Clear();
        _mensajesPendientes.Clear();
        Descartado = true;
    }
}
