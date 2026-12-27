using Ascenso.Postulaciones.Application.IntegracionEventos;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Postulaciones.Eventos;
using Ascenso.Postulaciones.Infrastructure.Adapters.Mensajeria.Contratos;
using MassTransit;
using Microsoft.Extensions.Logging;
using AuditoriaContratos = Ascenso.Contratos.Auditoria;

namespace Ascenso.Postulaciones.Infrastructure.Adapters.Mensajeria;

/// <summary>
/// Publicador de eventos de integración del ciclo de vida de postulaciones mediante MassTransit/RabbitMQ.
/// </summary>
public sealed partial class PublicadorEventosPostulacionMassTransit : IPublicadorEventosPostulacion
{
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

        try
        {
            await _publishEndpoint.Publish(evento, cancellationToken);
            LogEventoPostulacionPublicado(
                _logger,
                evento.EventId,
                evento.PostulacionId,
                nameof(PostulacionRecibidaEvento));
        }
        catch (Exception excepcion) when (excepcion is not OperationCanceledException)
        {
            LogAdvertenciaPublicacionEventoPostulacion(
                _logger,
                evento.EventId,
                evento.PostulacionId,
                nameof(PostulacionRecibidaEvento),
                excepcion);
        }

        var sobreHechoReportable = CrearSobreHechoReportablePostulacionRecibida(evento);
        try
        {
            await _publishEndpoint.Publish(
                sobreHechoReportable,
                ctx =>
                {
                    ctx.MessageId = sobreHechoReportable.EventId;
                    ctx.CorrelationId = sobreHechoReportable.CorrelationId;
                },
                cancellationToken);
            LogHechoReportablePublicado(
                _logger,
                sobreHechoReportable.EventId,
                sobreHechoReportable.CorrelationId,
                evento.PostulacionId,
                sobreHechoReportable.Payload.TipoHecho);
        }
        catch (Exception excepcion) when (excepcion is not OperationCanceledException)
        {
            LogAdvertenciaPublicacionHechoReportable(
                _logger,
                sobreHechoReportable.EventId,
                sobreHechoReportable.CorrelationId,
                evento.PostulacionId,
                sobreHechoReportable.Payload.TipoHecho,
                excepcion);
        }
    }

    private static AuditoriaContratos.EventoIntegracion<AuditoriaContratos.HechoReportable>
        CrearSobreHechoReportablePostulacionRecibida(PostulacionRecibidaEvento evento)
    {
        var fechaEventoUtc = evento.FechaEnvio.ToUniversalTime();
        var correlationId = evento.CorrelationId != Guid.Empty
            ? evento.CorrelationId
            : evento.PostulacionId;

        return new AuditoriaContratos.EventoIntegracion<AuditoriaContratos.HechoReportable>
        {
            EventId = evento.EventId,
            OccurredAt = fechaEventoUtc,
            CorrelationId = correlationId,
            Producer = RutasMensajeriaAuditoria.NombreProductor,
            AggregateId = evento.PostulacionId,
            AggregateVersion = 1,
            Payload = new AuditoriaContratos.HechoReportable(
                TipoHecho: RutasMensajeriaAuditoria.TipoHechoPostulacionRecibida,
                ProgramaBecaId: evento.ProgramaBecaId,
                PeriodoAcademicoId: evento.PeriodoAcademicoId,
                UniversidadAliadaId: null,
                CarreraId: null,
                PostulanteEstudianteId: evento.PostulanteId,
                BecaId: null,
                Monto: null,
                Moneda: null,
                DonanteId: null,
                RangoIngresoFamiliar: null,
                PromedioAcademico: null)
        };
    }

    public async Task PublicarDocumentoRechazadoAsync(
        DocumentoPostulacionRechazadoEvento evento,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(evento);
        await _publishEndpoint.Publish(evento, cancellationToken);
        LogEventoPostulacionPublicado(_logger, evento.EventId, evento.PostulacionId, nameof(DocumentoPostulacionRechazadoEvento));
    }

    public async Task PublicarDocumentoSubsanadoAsync(
        DocumentoPostulacionSubsanadoEvento evento,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(evento);
        await _publishEndpoint.Publish(evento, cancellationToken);
        LogEventoPostulacionPublicado(_logger, evento.EventId, evento.PostulacionId, nameof(DocumentoPostulacionSubsanadoEvento));
    }

    public async Task PublicarSubsanacionReabiertaAsync(
        SubsanacionDocumentalReabiertaEvento evento,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(evento);
        await _publishEndpoint.Publish(evento, cancellationToken);
        LogEventoPostulacionPublicado(_logger, evento.EventId, evento.PostulacionId, nameof(SubsanacionDocumentalReabiertaEvento));
    }

    public async Task PublicarPostulacionDictaminadaNoElegibleAsync(
        PostulacionDictaminadaNoElegibleEvento evento,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(evento);

        var sobreIntegracion = PostulacionDictaminadaNoElegiblePayload.CrearSobreIntegracion(evento);
        await _publishEndpoint.Publish(sobreIntegracion, cancellationToken);
        LogEventoPostulacionPublicado(_logger, sobreIntegracion.EventId, evento.PostulacionId, nameof(PostulacionDictaminadaNoElegiblePayload));
    }

    public async Task PublicarPostulacionElegibleParaEvaluacionAsync(
        PostulacionElegibleParaEvaluacionEvento evento,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(evento);
        await _publishEndpoint.Publish(evento, cancellationToken);
        LogEventoPostulacionPublicado(_logger, evento.EventId, evento.PostulacionId, nameof(PostulacionElegibleParaEvaluacionEvento));
    }

    public async Task PublicarElegibilidadAnuladaPorExcepcionAsync(
        ElegibilidadAnuladaPorExcepcionEvento evento,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(evento);

        var sobreIntegracion = ElegibilidadAnuladaPorExcepcionPayload.CrearSobreIntegracion(evento);
        await _publishEndpoint.Publish(sobreIntegracion, cancellationToken);
        LogEventoPostulacionPublicado(_logger, sobreIntegracion.EventId, evento.PostulacionId, nameof(ElegibilidadAnuladaPorExcepcionPayload));
    }

    public async Task PublicarPostulacionRetiradaVoluntariamenteAsync(
        PostulacionRetiradaVoluntariamenteEvento evento,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(evento);

        var sobreIntegracion = PostulacionRetiradaVoluntariamentePayload.CrearSobreIntegracion(evento);
        await _publishEndpoint.Publish(sobreIntegracion, cancellationToken);
        LogEventoPostulacionPublicado(_logger, sobreIntegracion.EventId, evento.PostulacionId, nameof(PostulacionRetiradaVoluntariamentePayload));
    }

    [LoggerMessage(
        EventId = 4201,
        Level = LogLevel.Information,
        Message = "Evento de integración {EventId} para postulación {PostulacionId} ({TipoEvento}) encolado en MassTransit.")]
    private static partial void LogEventoPostulacionPublicado(
        ILogger logger,
        Guid eventId,
        Guid postulacionId,
        string tipoEvento);

    [LoggerMessage(
        EventId = 4202,
        Level = LogLevel.Information,
        Message = "Hecho reportable {TipoHecho} (eventId={EventId}, correlationId={CorrelationId}) publicado para postulación {PostulacionId}.")]
    private static partial void LogHechoReportablePublicado(
        ILogger logger,
        Guid eventId,
        Guid correlationId,
        Guid postulacionId,
        string tipoHecho);

    [LoggerMessage(
        EventId = 4203,
        Level = LogLevel.Warning,
        Message = "No se pudo publicar el evento de integración {TipoEvento} (eventId={EventId}) para postulación {PostulacionId}. La transacción principal se mantiene confirmada (DEC-08).")]
    private static partial void LogAdvertenciaPublicacionEventoPostulacion(
        ILogger logger,
        Guid eventId,
        Guid postulacionId,
        string tipoEvento,
        Exception exception);

    [LoggerMessage(
        EventId = 4204,
        Level = LogLevel.Warning,
        Message = "No se pudo publicar el hecho reportable {TipoHecho} (eventId={EventId}, correlationId={CorrelationId}) para postulación {PostulacionId}. La transacción principal se mantiene confirmada (DEC-08).")]
    private static partial void LogAdvertenciaPublicacionHechoReportable(
        ILogger logger,
        Guid eventId,
        Guid correlationId,
        Guid postulacionId,
        string tipoHecho,
        Exception exception);
}
