using Ascenso.Postulaciones.Application.IntegracionEventos;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Postulaciones.Eventos;
using MassTransit;
using Microsoft.Extensions.Logging;

namespace Ascenso.Postulaciones.Infrastructure.Adapters.Mensajeria;

/// <summary>
/// Publicador de eventos de integración del ciclo de vida de postulaciones mediante MassTransit/RabbitMQ.
/// </summary>
public sealed class PublicadorEventosPostulacionMassTransit : IPublicadorEventosPostulacion
{
    private static readonly Action<ILogger, Guid, Guid, string, Exception?> _logEventoPublicado =
        LoggerMessage.Define<Guid, Guid, string>(
            LogLevel.Information,
            new EventId(4201, nameof(PublicarPostulacionDictaminadaNoElegibleAsync)),
            "Evento de integración {EventId} para postulación {PostulacionId} ({TipoEvento}) encolado en MassTransit.");

    private readonly IPublishEndpoint _publishEndpoint;
    private readonly ILogger<PublicadorEventosPostulacionMassTransit> _logger;

    public PublicadorEventosPostulacionMassTransit(
        IPublishEndpoint publishEndpoint,
        ILogger<PublicadorEventosPostulacionMassTransit> logger)
    {
        _publishEndpoint = publishEndpoint ?? throw new ArgumentNullException(nameof(publishEndpoint));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task PublicarPostulacionRecibidaAsync(
        PostulacionRecibidaEvento evento,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(evento);
        await _publishEndpoint.Publish(evento, cancellationToken);
        _logEventoPublicado(_logger, evento.EventId, evento.PostulacionId, nameof(PostulacionRecibidaEvento), null);
    }

    public async Task PublicarDocumentoRechazadoAsync(
        DocumentoPostulacionRechazadoEvento evento,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(evento);
        await _publishEndpoint.Publish(evento, cancellationToken);
        _logEventoPublicado(_logger, evento.EventId, evento.PostulacionId, nameof(DocumentoPostulacionRechazadoEvento), null);
    }

    public async Task PublicarDocumentoSubsanadoAsync(
        DocumentoPostulacionSubsanadoEvento evento,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(evento);
        await _publishEndpoint.Publish(evento, cancellationToken);
        _logEventoPublicado(_logger, evento.EventId, evento.PostulacionId, nameof(DocumentoPostulacionSubsanadoEvento), null);
    }

    public async Task PublicarSubsanacionReabiertaAsync(
        SubsanacionDocumentalReabiertaEvento evento,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(evento);
        await _publishEndpoint.Publish(evento, cancellationToken);
        _logEventoPublicado(_logger, evento.EventId, evento.PostulacionId, nameof(SubsanacionDocumentalReabiertaEvento), null);
    }

    public async Task PublicarPostulacionDictaminadaNoElegibleAsync(
        PostulacionDictaminadaNoElegibleEvento evento,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(evento);

        var sobreIntegracion = PostulacionDictaminadaNoElegiblePayload.CrearSobreIntegracion(evento);
        await _publishEndpoint.Publish(sobreIntegracion, cancellationToken);
        _logEventoPublicado(_logger, sobreIntegracion.EventId, evento.PostulacionId, nameof(PostulacionDictaminadaNoElegiblePayload), null);
    }

    public async Task PublicarPostulacionElegibleParaEvaluacionAsync(
        PostulacionElegibleParaEvaluacionEvento evento,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(evento);
        await _publishEndpoint.Publish(evento, cancellationToken);
        _logEventoPublicado(_logger, evento.EventId, evento.PostulacionId, nameof(PostulacionElegibleParaEvaluacionEvento), null);
    }

    public async Task PublicarElegibilidadAnuladaPorExcepcionAsync(
        ElegibilidadAnuladaPorExcepcionEvento evento,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(evento);

        var sobreIntegracion = ElegibilidadAnuladaPorExcepcionPayload.CrearSobreIntegracion(evento);
        await _publishEndpoint.Publish(sobreIntegracion, cancellationToken);
        _logEventoPublicado(_logger, sobreIntegracion.EventId, evento.PostulacionId, nameof(ElegibilidadAnuladaPorExcepcionPayload), null);
    }

    public async Task PublicarPostulacionRetiradaVoluntariamenteAsync(
        PostulacionRetiradaVoluntariamenteEvento evento,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(evento);

        var sobreIntegracion = PostulacionRetiradaVoluntariamentePayload.CrearSobreIntegracion(evento);
        await _publishEndpoint.Publish(sobreIntegracion, cancellationToken);
        _logEventoPublicado(_logger, sobreIntegracion.EventId, evento.PostulacionId, nameof(PostulacionRetiradaVoluntariamentePayload), null);
    }
}
