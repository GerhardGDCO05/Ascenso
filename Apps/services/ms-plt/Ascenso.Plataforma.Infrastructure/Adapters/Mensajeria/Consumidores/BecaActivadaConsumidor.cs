using Ascenso.Plataforma.Application.Identidad.Comandos.ProcesarBecaActivada;
using Ascenso.Plataforma.Infrastructure.Adapters.Mensajeria.Contratos.Becas;
using MassTransit;
using Microsoft.Extensions.Logging;

namespace Ascenso.Plataforma.Infrastructure.Adapters.Mensajeria.Consumidores;

/// <summary>
/// Consumidor MassTransit de <c>BecaActivada</c> que solicita la asignación aditiva del rol <c>BECARIO</c> en Keycloak.
/// </summary>
public sealed partial class BecaActivadaConsumidor : IConsumer<BecaActivadaMensaje>
{
    private readonly ProcesarBecaActivadaCommandHandler _handler;
    private readonly ILogger<BecaActivadaConsumidor> _logger;

    public BecaActivadaConsumidor(
        ProcesarBecaActivadaCommandHandler handler,
        ILogger<BecaActivadaConsumidor> logger)
    {
        ArgumentNullException.ThrowIfNull(handler);
        ArgumentNullException.ThrowIfNull(logger);
        _handler = handler;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<BecaActivadaMensaje> context)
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
            new ProcesarBecaActivadaCommand(
                mensaje.EventId,
                mensaje.CorrelationId,
                payload.BecaId,
                payload.OfertaId,
                payload.PostulacionId,
                payload.ProgramaBecaId,
                payload.PeriodoAcademicoId,
                payload.PostulanteEstudianteId),
            context.CancellationToken);

        if (resultado.OmitidoPorDuplicado)
        {
            LogDuplicado(_logger, mensaje.EventId, payload.BecaId);
            return;
        }

        if (!string.IsNullOrWhiteSpace(resultado.CodigoAdvertencia))
        {
            LogAdvertencia(
                _logger,
                mensaje.EventId,
                mensaje.CorrelationId,
                payload.BecaId,
                resultado.CodigoAdvertencia);
            return;
        }

        LogProcesado(_logger, mensaje.EventId, payload.BecaId, resultado.RolAsignado);
    }

    [LoggerMessage(
        EventId = 3251,
        Level = LogLevel.Warning,
        Message = "BecaActivada descartado por payload nulo (MessageId {MessageId}).")]
    private static partial void LogPayloadNulo(ILogger logger, Guid? messageId);

    [LoggerMessage(
        EventId = 3252,
        Level = LogLevel.Information,
        Message = "BecaActivada deduplicado por EventId {EventId} para beca {BecaId}.")]
    private static partial void LogDuplicado(ILogger logger, Guid eventId, Guid becaId);

    [LoggerMessage(
        EventId = 3253,
        Level = LogLevel.Warning,
        Message = "BecaActivada {EventId} (correlación {CorrelationId}, beca {BecaId}) procesado con advertencia {CodigoAdvertencia}.")]
    private static partial void LogAdvertencia(
        ILogger logger,
        Guid eventId,
        Guid correlationId,
        Guid becaId,
        string codigoAdvertencia);

    [LoggerMessage(
        EventId = 3254,
        Level = LogLevel.Information,
        Message = "BecaActivada {EventId} para beca {BecaId} procesado (RolBecarioAsignado={RolAsignado}).")]
    private static partial void LogProcesado(
        ILogger logger,
        Guid eventId,
        Guid becaId,
        bool rolAsignado);
}
