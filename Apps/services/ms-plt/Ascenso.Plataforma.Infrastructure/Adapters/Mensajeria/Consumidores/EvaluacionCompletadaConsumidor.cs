using Ascenso.Plataforma.Application.Comunicaciones.Comandos.MarcarPlazoComiteCumplido;
using Ascenso.Plataforma.Application.IntegracionEventos;
using MassTransit;
using Microsoft.Extensions.Logging;

namespace Ascenso.Plataforma.Infrastructure.Adapters.Mensajeria.Consumidores;

/// <summary>
/// Consumidor MassTransit del evento <c>EvaluacionCompletada</c> publicado por <c>MS-POS</c> (HU 31.2).
/// </summary>
public sealed partial class EvaluacionCompletadaConsumidor
    : IConsumer<EventoIntegracion<EvaluacionCompletadaPayload>>
{
    private readonly MarcarPlazoComiteCumplidoCommandHandler _handler;
    private readonly ILogger<EvaluacionCompletadaConsumidor> _logger;

    public EvaluacionCompletadaConsumidor(
        MarcarPlazoComiteCumplidoCommandHandler handler,
        ILogger<EvaluacionCompletadaConsumidor> logger)
    {
        ArgumentNullException.ThrowIfNull(handler);
        ArgumentNullException.ThrowIfNull(logger);
        _handler = handler;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<EventoIntegracion<EvaluacionCompletadaPayload>> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var payload = context.Message?.Payload;
        if (payload is null)
        {
            return;
        }

        var actualizado = await _handler.EjecutarAsync(
            new MarcarPlazoComiteCumplidoCommand(payload.AsignacionEvaluacionId, payload.EvaluadorId),
            context.CancellationToken);

        if (!actualizado)
        {
            LogPlazoOmitido(_logger, payload.AsignacionEvaluacionId, payload.EvaluadorId);
        }
    }

    [LoggerMessage(
        EventId = 3104,
        Level = LogLevel.Information,
        Message = "EvaluacionCompletada omitida (plazo inexistente o ya cumplido) para asignación {AsignacionId} y evaluador {EvaluadorId}.")]
    private static partial void LogPlazoOmitido(ILogger logger, Guid asignacionId, Guid evaluadorId);
}
