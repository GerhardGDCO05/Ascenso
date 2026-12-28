using Ascenso.Plataforma.Application.Comunicaciones.Comandos.ProcesarHitosPostulante;
using Ascenso.Plataforma.Application.Comunicaciones.DTOs;
using Ascenso.Plataforma.Infrastructure.Adapters.Mensajeria.Contratos.Postulaciones;
using MassTransit;
using Microsoft.Extensions.Logging;

namespace Ascenso.Plataforma.Infrastructure.Adapters.Mensajeria.Consumidores;

/// <summary>
/// Consumidor MassTransit de los hitos del postulante publicados por <c>MS-POS</c> (RF-29 / RF-30):
/// postulación recibida, documentos observados o subsanados, reapertura y resultado de elegibilidad.
/// </summary>
public sealed partial class HitosPostulacionConsumidor
    : IConsumer<PostulacionRecibidaMensaje>,
        IConsumer<DocumentoPostulacionRechazadoMensaje>,
        IConsumer<DocumentoPostulacionSubsanadoMensaje>,
        IConsumer<SubsanacionDocumentalReabiertaMensaje>,
        IConsumer<PostulacionElegibleParaEvaluacionMensaje>,
        IConsumer<PostulacionDictaminadaNoElegibleMensaje>
{
    private readonly ProcesarHitosPostulanteCommandHandler _handler;
    private readonly ILogger<HitosPostulacionConsumidor> _logger;

    public HitosPostulacionConsumidor(
        ProcesarHitosPostulanteCommandHandler handler,
        ILogger<HitosPostulacionConsumidor> logger)
    {
        ArgumentNullException.ThrowIfNull(handler);
        ArgumentNullException.ThrowIfNull(logger);
        _handler = handler;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<PostulacionRecibidaMensaje> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var m = context.Message;
        Registrar(m.EventId, await _handler.EjecutarAsync(
            new NotificarPostulacionRecibidaCommand(
                m.EventId,
                Correlacion(m),
                m.PostulacionId,
                m.CodigoPostulacion,
                m.PostulanteId,
                m.ProgramaBecaId,
                m.PeriodoAcademicoId),
            context.CancellationToken));
    }

    public async Task Consume(ConsumeContext<DocumentoPostulacionRechazadoMensaje> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var m = context.Message;
        Registrar(m.EventId, await _handler.EjecutarAsync(
            new NotificarDocumentoRechazadoCommand(
                m.EventId,
                Correlacion(m),
                m.PostulacionId,
                m.CodigoPostulacion,
                m.PostulanteId,
                m.DocumentoPostulacionId,
                m.MotivoRechazo,
                m.FechaLimiteCorreccion),
            context.CancellationToken));
    }

    public async Task Consume(ConsumeContext<DocumentoPostulacionSubsanadoMensaje> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var m = context.Message;
        Registrar(m.EventId, await _handler.EjecutarAsync(
            new RegistrarDocumentoSubsanadoCommand(
                m.EventId,
                Correlacion(m),
                m.PostulacionId,
                m.PostulanteId,
                m.DocumentoPostulacionId),
            context.CancellationToken));
    }

    public async Task Consume(ConsumeContext<SubsanacionDocumentalReabiertaMensaje> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var m = context.Message;
        Registrar(m.EventId, await _handler.EjecutarAsync(
            new NotificarSubsanacionReabiertaCommand(
                m.EventId,
                Correlacion(m),
                m.PostulacionId,
                m.CodigoPostulacion,
                m.PostulanteId,
                m.NuevaFechaLimiteCorreccion,
                m.DocumentosReabiertosIds),
            context.CancellationToken));
    }

    public async Task Consume(ConsumeContext<PostulacionElegibleParaEvaluacionMensaje> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var m = context.Message;
        Registrar(m.EventId, await _handler.EjecutarAsync(
            new NotificarResultadoElegibilidadCommand(
                m.EventId,
                Correlacion(m),
                m.PostulacionId,
                m.CodigoPostulacion,
                m.PostulanteId,
                Elegible: true),
            context.CancellationToken));
    }

    public async Task Consume(ConsumeContext<PostulacionDictaminadaNoElegibleMensaje> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var m = context.Message;
        if (m?.Payload is not { } p)
        {
            LogPayloadNulo(_logger, context.MessageId);
            return;
        }

        Registrar(m.EventId, await _handler.EjecutarAsync(
            new NotificarResultadoElegibilidadCommand(
                m.EventId,
                m.CorrelationId == Guid.Empty ? p.PostulacionId : m.CorrelationId,
                p.PostulacionId,
                p.CodigoPostulacion,
                p.PostulanteId,
                Elegible: false,
                p.ResumenSinPii),
            context.CancellationToken));
    }

    private static Guid Correlacion(EventoPostulacionMensaje mensaje) =>
        mensaje.CorrelationId == Guid.Empty ? mensaje.PostulacionId : mensaje.CorrelationId;

    private void Registrar(Guid eventId, ResultadoProcesamientoHitoPostulante resultado)
    {
        if (resultado.OmitidoPorDuplicado)
        {
            LogDuplicado(_logger, eventId);
        }
        else if (!string.IsNullOrWhiteSpace(resultado.CodigoAdvertencia))
        {
            LogAdvertencia(_logger, eventId, resultado.CodigoAdvertencia);
        }
    }

    [LoggerMessage(EventId = 3285, Level = LogLevel.Warning, Message = "PostulacionDictaminadaNoElegible descartado por payload nulo (MessageId {MessageId}).")]
    private static partial void LogPayloadNulo(ILogger logger, Guid? messageId);

    [LoggerMessage(EventId = 3286, Level = LogLevel.Information, Message = "Hito del postulante deduplicado por EventId {EventId}.")]
    private static partial void LogDuplicado(ILogger logger, Guid eventId);

    [LoggerMessage(EventId = 3287, Level = LogLevel.Warning, Message = "Hito del postulante {EventId} procesado con advertencia {CodigoAdvertencia}.")]
    private static partial void LogAdvertencia(ILogger logger, Guid eventId, string codigoAdvertencia);
}
