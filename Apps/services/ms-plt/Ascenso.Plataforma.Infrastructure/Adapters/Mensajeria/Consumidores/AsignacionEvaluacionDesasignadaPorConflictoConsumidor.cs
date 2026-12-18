using Ascenso.Plataforma.Application.Comunicaciones.Comandos.MarcarPlazoComiteCumplido;
using Ascenso.Plataforma.Application.IntegracionEventos;
using MassTransit;
using Microsoft.Extensions.Logging;

namespace Ascenso.Plataforma.Infrastructure.Adapters.Mensajeria.Consumidores;

/// <summary>
/// Consumidor MassTransit del evento <c>AsignacionEvaluacionDesasignadaPorConflicto</c> publicado por <c>MS-POS</c> (RF-39 / HU 31.2).
/// </summary>
public sealed partial class AsignacionEvaluacionDesasignadaPorConflictoConsumidor
    : IConsumer<EventoIntegracion<AsignacionEvaluacionDesasignadaPorConflictoPayload>>
{
    private readonly MarcarPlazoComiteCumplidoCommandHandler _handler;
    private readonly ILogger<AsignacionEvaluacionDesasignadaPorConflictoConsumidor> _logger;

    public AsignacionEvaluacionDesasignadaPorConflictoConsumidor(
        MarcarPlazoComiteCumplidoCommandHandler handler,
        ILogger<AsignacionEvaluacionDesasignadaPorConflictoConsumidor> logger)
    {
        ArgumentNullException.ThrowIfNull(handler);
        ArgumentNullException.ThrowIfNull(logger);
        _handler = handler;
        _logger = logger;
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

        var actualizado = await _handler.EjecutarAsync(
            new MarcarPlazoComiteCumplidoCommand(payload.AsignacionEvaluacionId, payload.EvaluadorId),
            context.CancellationToken);

        if (!actualizado)
        {
            LogPlazoOmitido(_logger, payload.AsignacionEvaluacionId, payload.EvaluadorId);
        }
    }

    [LoggerMessage(
        EventId = 3105,
        Level = LogLevel.Information,
        Message = "AsignacionEvaluacionDesasignadaPorConflicto omitida (plazo inexistente o ya cumplido) para asignación {AsignacionId} y evaluador {EvaluadorId}.")]
    private static partial void LogPlazoOmitido(ILogger logger, Guid asignacionId, Guid evaluadorId);
}
