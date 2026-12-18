using Ascenso.Plataforma.Application.Comunicaciones.Comandos.MarcarPlazoComiteCumplido;
using Ascenso.Plataforma.Application.IntegracionEventos;
using MassTransit;

namespace Ascenso.Plataforma.Infrastructure.Adapters.Mensajeria.Consumidores;

/// <summary>
/// Consumidor MassTransit del evento <c>AsignacionEvaluacionDesasignadaPorConflicto</c> publicado por <c>MS-POS</c> (RF-39 / HU 31.2).
/// </summary>
public sealed class AsignacionEvaluacionDesasignadaPorConflictoConsumidor
    : IConsumer<EventoIntegracion<AsignacionEvaluacionDesasignadaPorConflictoPayload>>
{
    private readonly MarcarPlazoComiteCumplidoCommandHandler _handler;

    public AsignacionEvaluacionDesasignadaPorConflictoConsumidor(
        MarcarPlazoComiteCumplidoCommandHandler handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        _handler = handler;
    }

    public async Task Consume(
        ConsumeContext<EventoIntegracion<AsignacionEvaluacionDesasignadaPorConflictoPayload>> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var payload = context.Message?.Payload;
        if (payload is null)
        {
            return;
        }

        await _handler.EjecutarAsync(
            new MarcarPlazoComiteCumplidoCommand(payload.AsignacionEvaluacionId, payload.EvaluadorId),
            context.CancellationToken);
    }
}
