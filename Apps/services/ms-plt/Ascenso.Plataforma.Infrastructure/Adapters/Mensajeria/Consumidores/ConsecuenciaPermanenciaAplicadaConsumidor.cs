using Ascenso.Plataforma.Application.Comunicaciones.Comandos.ProcesarConsecuenciaPermanenciaAplicada;
using Ascenso.Plataforma.Infrastructure.Adapters.Mensajeria.Contratos.Becas;
using MassTransit;
using Microsoft.Extensions.Logging;

namespace Ascenso.Plataforma.Infrastructure.Adapters.Mensajeria.Consumidores;

/// <summary>
/// Consumidor MassTransit del evento <c>ConsecuenciaPermanenciaAplicada</c> publicado por <c>MS-BEC</c>.
/// </summary>
public sealed partial class ConsecuenciaPermanenciaAplicadaConsumidor
    : IConsumer<ConsecuenciaPermanenciaAplicadaMensaje>
{
    private readonly ProcesarConsecuenciaPermanenciaAplicadaCommandHandler _handler;
    private readonly ILogger<ConsecuenciaPermanenciaAplicadaConsumidor> _logger;

    public ConsecuenciaPermanenciaAplicadaConsumidor(
        ProcesarConsecuenciaPermanenciaAplicadaCommandHandler handler,
        ILogger<ConsecuenciaPermanenciaAplicadaConsumidor> logger)
    {
        ArgumentNullException.ThrowIfNull(handler);
        ArgumentNullException.ThrowIfNull(logger);
        _handler = handler;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<ConsecuenciaPermanenciaAplicadaMensaje> context)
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
            new ProcesarConsecuenciaPermanenciaAplicadaCommand(
                mensaje.EventId,
                mensaje.CorrelationId,
                payload.EvaluacionPermanenciaId,
                payload.ReporteAcademicoId,
                payload.BecaId,
                payload.ConsecuenciaAplicada,
                payload.PostulanteEstudianteId),
            context.CancellationToken);

        if (resultado.OmitidoPorDuplicado)
        {
            LogDuplicado(_logger, mensaje.EventId, payload.BecaId);
            return;
        }

        if (resultado.OmitidoPorCorrelacion)
        {
            LogDeduplicadoPorCorrelacion(
                _logger,
                mensaje.EventId,
                mensaje.CorrelationId,
                payload.BecaId,
                payload.ConsecuenciaAplicada);
            return;
        }

        if (!string.IsNullOrWhiteSpace(resultado.CodigoAdvertencia))
        {
            LogAdvertenciaTolerante(
                _logger,
                mensaje.EventId,
                mensaje.CorrelationId,
                payload.BecaId,
                payload.ConsecuenciaAplicada,
                resultado.CodigoAdvertencia);
        }
    }

    [LoggerMessage(
        EventId = 3231,
        Level = LogLevel.Warning,
        Message = "ConsecuenciaPermanenciaAplicada descartado por payload nulo (MessageId {MessageId}).")]
    private static partial void LogPayloadNulo(ILogger logger, Guid? messageId);

    [LoggerMessage(
        EventId = 3232,
        Level = LogLevel.Information,
        Message = "ConsecuenciaPermanenciaAplicada deduplicado por EventId {EventId} para beca {BecaId}.")]
    private static partial void LogDuplicado(ILogger logger, Guid eventId, Guid becaId);

    [LoggerMessage(
        EventId = 3233,
        Level = LogLevel.Information,
        Message = "ConsecuenciaPermanenciaAplicada {EventId} ({ConsecuenciaAplicada}) deduplicada por correlación ({CorrelationId}, {BecaId}); notificación omitida.")]
    private static partial void LogDeduplicadoPorCorrelacion(
        ILogger logger,
        Guid eventId,
        Guid correlationId,
        Guid becaId,
        string consecuenciaAplicada);

    [LoggerMessage(
        EventId = 3234,
        Level = LogLevel.Warning,
        Message = "ConsecuenciaPermanenciaAplicada {EventId} (correlación {CorrelationId}, beca {BecaId}, consecuencia {ConsecuenciaAplicada}) procesado con advertencia {CodigoAdvertencia}.")]
    private static partial void LogAdvertenciaTolerante(
        ILogger logger,
        Guid eventId,
        Guid correlationId,
        Guid becaId,
        string consecuenciaAplicada,
        string codigoAdvertencia);
}
