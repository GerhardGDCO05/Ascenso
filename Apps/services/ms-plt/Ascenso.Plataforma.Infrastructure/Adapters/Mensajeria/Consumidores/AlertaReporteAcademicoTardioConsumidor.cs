using Ascenso.Plataforma.Application.Comunicaciones.Comandos.ProcesarAlertaReporteAcademicoTardio;
using Ascenso.Plataforma.Infrastructure.Adapters.Mensajeria.Contratos.Becas;
using MassTransit;
using Microsoft.Extensions.Logging;

namespace Ascenso.Plataforma.Infrastructure.Adapters.Mensajeria.Consumidores;

/// <summary>
/// Consumidor MassTransit del evento <c>AlertaReporteAcademicoTardio</c> publicado por <c>MS-BEC</c> (RN-BEC-05).
/// </summary>
public sealed partial class AlertaReporteAcademicoTardioConsumidor
    : IConsumer<AlertaReporteAcademicoTardioMensaje>
{
    private readonly ProcesarAlertaReporteAcademicoTardioCommandHandler _handler;
    private readonly ILogger<AlertaReporteAcademicoTardioConsumidor> _logger;

    public AlertaReporteAcademicoTardioConsumidor(
        ProcesarAlertaReporteAcademicoTardioCommandHandler handler,
        ILogger<AlertaReporteAcademicoTardioConsumidor> logger)
    {
        ArgumentNullException.ThrowIfNull(handler);
        ArgumentNullException.ThrowIfNull(logger);
        _handler = handler;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<AlertaReporteAcademicoTardioMensaje> context)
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
            new ProcesarAlertaReporteAcademicoTardioCommand(
                mensaje.EventId,
                mensaje.CorrelationId,
                payload.ReporteAcademicoId,
                payload.BecaId,
                payload.ProgramaBecaId,
                payload.PeriodoAcademicoId,
                payload.FechaLimitePeriodo),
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
                payload.ProgramaBecaId,
                payload.BecaId,
                resultado.CodigoAdvertencia);
        }
    }

    [LoggerMessage(
        EventId = 3211,
        Level = LogLevel.Warning,
        Message = "AlertaReporteAcademicoTardio descartado por payload nulo (MessageId {MessageId}).")]
    private static partial void LogPayloadNulo(ILogger logger, Guid? messageId);

    [LoggerMessage(
        EventId = 3212,
        Level = LogLevel.Information,
        Message = "AlertaReporteAcademicoTardio deduplicado por EventId {EventId} para beca {BecaId}.")]
    private static partial void LogDuplicado(ILogger logger, Guid eventId, Guid becaId);

    [LoggerMessage(
        EventId = 3213,
        Level = LogLevel.Warning,
        Message = "AlertaReporteAcademicoTardio {EventId} (correlación {CorrelationId}, programa {ProgramaBecaId}, beca {BecaId}) procesado con advertencia {CodigoAdvertencia}.")]
    private static partial void LogAdvertenciaTolerante(
        ILogger logger,
        Guid eventId,
        Guid correlationId,
        Guid programaBecaId,
        Guid becaId,
        string codigoAdvertencia);
}
