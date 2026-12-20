using Ascenso.Postulaciones.Application.IntegracionEventos;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Infrastructure.Adapters.Mensajeria.Contratos;
using MassTransit;
using Microsoft.Extensions.Logging;

namespace Ascenso.Postulaciones.Infrastructure.Adapters.Mensajeria;

/// <summary>
/// Publicador MassTransit/RabbitMQ de eventos del comité hacia <c>MS-PLT</c> (RF-31 / DEC-08).
/// Aplica semántica <em>fire-and-forget</em> post-commit: fija <c>MessageId = EventId</c> y
/// <c>CorrelationId</c> para Idempotent Inbox y registra cualquier fallo no-cancelación sin propagarlo al cliente.
/// </summary>
public sealed partial class PublicadorEventosComiteMassTransit : IPublicadorEventosComite
{
    public const string NombreProductor = "ms-postulaciones";

    private readonly IPublishEndpoint _publishEndpoint;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<PublicadorEventosComiteMassTransit> _logger;

    public PublicadorEventosComiteMassTransit(
        IPublishEndpoint publishEndpoint,
        TimeProvider timeProvider,
        ILogger<PublicadorEventosComiteMassTransit> logger)
    {
        _publishEndpoint = publishEndpoint ?? throw new ArgumentNullException(nameof(publishEndpoint));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task PublicarEvaluadoresAsignadosAsync(
        EvaluadoresAsignadosAPostulacionPayload payload,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(payload);

        var eventId = UuidV7.Nuevo();
        var correlationId = UuidV7.Nuevo();
        var sobre = new EvaluadoresAsignadosAPostulacionMensaje
        {
            EventId = eventId,
            OccurredAt = _timeProvider.GetUtcNow(),
            CorrelationId = correlationId,
            Producer = NombreProductor,
            AggregateId = payload.ConvocatoriaId,
            AggregateVersion = 1,
            Payload = payload
        };

        await PublicarConResilienciaAsync(
            sobre,
            sobre.EventId,
            sobre.CorrelationId,
            nameof(EvaluadoresAsignadosAPostulacionPayload),
            sobre.AggregateId,
            cancellationToken);
    }

    public async Task PublicarEvaluacionCompletadaAsync(
        EvaluacionCompletadaPayload payload,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(payload);

        var eventId = UuidV7.Nuevo();
        var correlationId = UuidV7.Nuevo();
        var sobre = new EvaluacionCompletadaMensaje
        {
            EventId = eventId,
            OccurredAt = _timeProvider.GetUtcNow(),
            CorrelationId = correlationId,
            Producer = NombreProductor,
            AggregateId = payload.AsignacionEvaluacionId,
            AggregateVersion = 1,
            Payload = payload
        };

        await PublicarConResilienciaAsync(
            sobre,
            sobre.EventId,
            sobre.CorrelationId,
            nameof(EvaluacionCompletadaPayload),
            sobre.AggregateId,
            cancellationToken);
    }

    public async Task PublicarAsignacionDesasignadaPorConflictoAsync(
        AsignacionEvaluacionDesasignadaPorConflictoPayload payload,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(payload);

        var eventId = UuidV7.Nuevo();
        var correlationId = UuidV7.Nuevo();
        var sobre = new AsignacionEvaluacionDesasignadaPorConflictoMensaje
        {
            EventId = eventId,
            OccurredAt = _timeProvider.GetUtcNow(),
            CorrelationId = correlationId,
            Producer = NombreProductor,
            AggregateId = payload.AsignacionEvaluacionId,
            AggregateVersion = 1,
            Payload = payload
        };

        await PublicarConResilienciaAsync(
            sobre,
            sobre.EventId,
            sobre.CorrelationId,
            nameof(AsignacionEvaluacionDesasignadaPorConflictoPayload),
            sobre.AggregateId,
            cancellationToken);
    }

    private async Task PublicarConResilienciaAsync<TMensaje>(
        TMensaje mensaje,
        Guid eventId,
        Guid correlationId,
        string tipoEvento,
        Guid aggregateId,
        CancellationToken cancellationToken)
        where TMensaje : class
    {
        try
        {
            await _publishEndpoint.Publish(
                mensaje,
                ctx =>
                {
                    ctx.MessageId = eventId;
                    ctx.CorrelationId = correlationId;
                },
                cancellationToken);

            LogEventoComitePublicado(_logger, tipoEvento, eventId, correlationId, aggregateId);
        }
        catch (Exception excepcion) when (excepcion is not OperationCanceledException)
        {
            LogErrorPublicacionEventoComite(_logger, tipoEvento, eventId, correlationId, aggregateId, excepcion);
        }
    }

    [LoggerMessage(
        EventId = 4301,
        Level = LogLevel.Information,
        Message = "Evento de comité {TipoEvento} ({EventId}, correlationId={CorrelationId}) publicado para agregado {AggregateId}.")]
    private static partial void LogEventoComitePublicado(
        ILogger logger,
        string tipoEvento,
        Guid eventId,
        Guid correlationId,
        Guid aggregateId);

    [LoggerMessage(
        EventId = 4302,
        Level = LogLevel.Error,
        Message = "No se pudo publicar el evento de comité {TipoEvento} ({EventId}, correlationId={CorrelationId}) para agregado {AggregateId}. La transacción ya fue confirmada (DEC-08).")]
    private static partial void LogErrorPublicacionEventoComite(
        ILogger logger,
        string tipoEvento,
        Guid eventId,
        Guid correlationId,
        Guid aggregateId,
        Exception exception);
}
