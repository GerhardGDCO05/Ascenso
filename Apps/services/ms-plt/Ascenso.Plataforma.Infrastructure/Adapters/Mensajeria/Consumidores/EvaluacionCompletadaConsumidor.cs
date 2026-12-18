using Ascenso.Plataforma.Application.Comunicaciones.Comandos.MarcarPlazoComiteCumplido;
using Ascenso.Plataforma.Application.IntegracionEventos;
using MassTransit;

namespace Ascenso.Plataforma.Infrastructure.Adapters.Mensajeria.Consumidores;

/// <summary>
/// Consumidor MassTransit del evento <c>EvaluacionCompletada</c> publicado por <c>MS-POS</c> (HU 31.2).
/// </summary>
public sealed class EvaluacionCompletadaConsumidor
    : IConsumer<EventoIntegracion<EvaluacionCompletadaPayload>>
{
    private readonly MarcarPlazoComiteCumplidoCommandHandler _handler;

    public EvaluacionCompletadaConsumidor(MarcarPlazoComiteCumplidoCommandHandler handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        _handler = handler;
    }

    public async Task Consume(ConsumeContext<EventoIntegracion<EvaluacionCompletadaPayload>> context)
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
