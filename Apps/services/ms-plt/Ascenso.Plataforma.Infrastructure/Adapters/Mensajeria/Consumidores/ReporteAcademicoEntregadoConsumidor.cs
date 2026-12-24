using Ascenso.Plataforma.Application.Comunicaciones.Comandos.ProcesarReporteAcademicoEntregado;
using Ascenso.Plataforma.Infrastructure.Adapters.Mensajeria.Contratos.Becas;
using MassTransit;
using Microsoft.Extensions.Logging;

namespace Ascenso.Plataforma.Infrastructure.Adapters.Mensajeria.Consumidores;

/// <summary>
/// Consumidor MassTransit del evento <c>ReporteAcademicoEntregado</c> publicado por <c>MS-BEC</c> (RN-PLT-06).
/// </summary>
public sealed partial class ReporteAcademicoEntregadoConsumidor
    : IConsumer<ReporteAcademicoEntregadoMensaje>
{
    private readonly ProcesarReporteAcademicoEntregadoCommandHandler _handler;
    private readonly ILogger<ReporteAcademicoEntregadoConsumidor> _logger;

    public ReporteAcademicoEntregadoConsumidor(
        ProcesarReporteAcademicoEntregadoCommandHandler handler,
        ILogger<ReporteAcademicoEntregadoConsumidor> logger)
    {
        ArgumentNullException.ThrowIfNull(handler);
        ArgumentNullException.ThrowIfNull(logger);
        _handler = handler;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<ReporteAcademicoEntregadoMensaje> context)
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
            new ProcesarReporteAcademicoEntregadoCommand(
                mensaje.EventId,
                mensaje.CorrelationId,
                payload.ReporteAcademicoId,
                payload.BecaId,
                payload.PeriodoAcademicoId,
                payload.FechaLimitePeriodo,
                payload.EntregaTardia,
                payload.PostulanteEstudianteId),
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
                payload.PeriodoAcademicoId,
                resultado.CodigoAdvertencia);
        }
    }

    [LoggerMessage(
        EventId = 3201,
        Level = LogLevel.Warning,
        Message = "ReporteAcademicoEntregado descartado por payload nulo (MessageId {MessageId}).")]
    private static partial void LogPayloadNulo(ILogger logger, Guid? messageId);

    [LoggerMessage(
        EventId = 3202,
        Level = LogLevel.Information,
        Message = "ReporteAcademicoEntregado deduplicado por EventId {EventId} para beca {BecaId}.")]
    private static partial void LogDuplicado(ILogger logger, Guid eventId, Guid becaId);

    [LoggerMessage(
        EventId = 3203,
        Level = LogLevel.Warning,
        Message = "ReporteAcademicoEntregado {EventId} (correlación {CorrelationId}, beca {BecaId}, periodo {PeriodoAcademicoId}) procesado con advertencia {CodigoAdvertencia}.")]
    private static partial void LogAdvertenciaTolerante(
        ILogger logger,
        Guid eventId,
        Guid correlationId,
        Guid becaId,
        Guid periodoAcademicoId,
        string codigoAdvertencia);
}
