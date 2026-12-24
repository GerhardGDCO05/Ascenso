using Ascenso.Plataforma.Application.Comunicaciones.Comandos.ProcesarEvaluacionPermanenciaRegistrada;
using Ascenso.Plataforma.Infrastructure.Adapters.Mensajeria.Contratos.Becas;
using MassTransit;
using Microsoft.Extensions.Logging;

namespace Ascenso.Plataforma.Infrastructure.Adapters.Mensajeria.Consumidores;

/// <summary>
/// Consumidor MassTransit del evento <c>EvaluacionPermanenciaRegistrada</c> publicado por <c>MS-BEC</c>.
/// </summary>
public sealed partial class EvaluacionPermanenciaRegistradaConsumidor
    : IConsumer<EvaluacionPermanenciaRegistradaMensaje>
{
    private readonly ProcesarEvaluacionPermanenciaRegistradaCommandHandler _handler;
    private readonly ILogger<EvaluacionPermanenciaRegistradaConsumidor> _logger;

    public EvaluacionPermanenciaRegistradaConsumidor(
        ProcesarEvaluacionPermanenciaRegistradaCommandHandler handler,
        ILogger<EvaluacionPermanenciaRegistradaConsumidor> logger)
    {
        ArgumentNullException.ThrowIfNull(handler);
        ArgumentNullException.ThrowIfNull(logger);
        _handler = handler;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<EvaluacionPermanenciaRegistradaMensaje> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var mensaje = context.Message;
        if (mensaje?.Payload is null)
        {
            LogPayloadNulo(_logger, context.MessageId);
            return;
        }

        var payload = mensaje.Payload;
        var resultado = await _handler.EjecutarAsync(
            new ProcesarEvaluacionPermanenciaRegistradaCommand(
                mensaje.EventId,
                mensaje.CorrelationId,
                payload.EvaluacionPermanenciaId,
                payload.ReporteAcademicoId,
                payload.BecaId,
                payload.CumpleCondiciones,
                payload.ConsecuenciaRecomendada,
                payload.ProgramaBecaId),
            context.CancellationToken);

        if (resultado.OmitidoPorDuplicado)
        {
            LogDuplicado(_logger, mensaje.EventId, payload.BecaId);
            return;
        }

        if (!string.IsNullOrWhiteSpace(resultado.CodigoAdvertencia))
        {
            LogAdvertenciaTolerante(
                _logger,
                mensaje.EventId,
                mensaje.CorrelationId,
                payload.BecaId,
                payload.EvaluacionPermanenciaId,
                resultado.CodigoAdvertencia);
        }
    }

    [LoggerMessage(
        EventId = 3221,
        Level = LogLevel.Warning,
        Message = "EvaluacionPermanenciaRegistrada descartado por payload nulo (MessageId {MessageId}).")]
    private static partial void LogPayloadNulo(ILogger logger, Guid? messageId);

    [LoggerMessage(
        EventId = 3222,
        Level = LogLevel.Information,
        Message = "EvaluacionPermanenciaRegistrada deduplicado por EventId {EventId} para beca {BecaId}.")]
    private static partial void LogDuplicado(ILogger logger, Guid eventId, Guid becaId);

    [LoggerMessage(
        EventId = 3223,
        Level = LogLevel.Warning,
        Message = "EvaluacionPermanenciaRegistrada {EventId} (correlación {CorrelationId}, beca {BecaId}, evaluación {EvaluacionPermanenciaId}) procesado con advertencia {CodigoAdvertencia}.")]
    private static partial void LogAdvertenciaTolerante(
        ILogger logger,
        Guid eventId,
        Guid correlationId,
        Guid becaId,
        Guid evaluacionPermanenciaId,
        string codigoAdvertencia);
}
