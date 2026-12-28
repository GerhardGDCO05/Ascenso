using Ascenso.Plataforma.Application.Comunicaciones.Comandos.ProcesarHitosPostulante;
using Ascenso.Plataforma.Application.Comunicaciones.DTOs;
using Ascenso.Plataforma.Infrastructure.Adapters.Mensajeria.Contratos.Becas;
using MassTransit;
using Microsoft.Extensions.Logging;

namespace Ascenso.Plataforma.Infrastructure.Adapters.Mensajeria.Consumidores;

/// <summary>
/// Consumidor MassTransit de los hitos del becario publicados por <c>MS-BEC</c> (RF-29 / RF-30):
/// historial de estados, oferta emitida, resultado de desembolsos y solicitud de renovación.
/// </summary>
public sealed partial class HitosBecarioConsumidor
    : IConsumer<HechoHistorialBecarioMensaje>,
        IConsumer<OfertaBecaEmitidaMensaje>,
        IConsumer<DesembolsoConfirmadoMensaje>,
        IConsumer<DesembolsoFallidoMensaje>,
        IConsumer<DesembolsosBecaSuspendidosMensaje>,
        IConsumer<DesembolsosBecaReanudadosMensaje>,
        IConsumer<PausaBecaAprobadaMensaje>,
        IConsumer<BecaReactivadaTrasPausaMensaje>,
        IConsumer<RenovacionBecaSolicitadaMensaje>
{
    private readonly ProcesarHitosPostulanteCommandHandler _handler;
    private readonly ILogger<HitosBecarioConsumidor> _logger;

    public HitosBecarioConsumidor(
        ProcesarHitosPostulanteCommandHandler handler,
        ILogger<HitosBecarioConsumidor> logger)
    {
        ArgumentNullException.ThrowIfNull(handler);
        ArgumentNullException.ThrowIfNull(logger);
        _handler = handler;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<HechoHistorialBecarioMensaje> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var mensaje = context.Message;
        if (mensaje?.Payload is not { } p)
        {
            LogPayloadNulo(_logger, nameof(HechoHistorialBecarioMensaje), context.MessageId);
            return;
        }

        Registrar(mensaje.EventId, await _handler.EjecutarAsync(
            new ProcesarHechoHistorialBecarioCommand(
                mensaje.EventId,
                mensaje.CorrelationId,
                p.PostulanteEstudianteId,
                p.BecaId,
                p.ProgramaBecaId,
                p.PeriodoAcademicoId,
                p.TipoEntidad,
                p.EntidadReferenciaId,
                p.EstadoAnterior,
                p.EstadoNuevo),
            context.CancellationToken));
    }

    public async Task Consume(ConsumeContext<OfertaBecaEmitidaMensaje> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var mensaje = context.Message;
        if (mensaje?.Payload is not { } p)
        {
            LogPayloadNulo(_logger, nameof(OfertaBecaEmitidaMensaje), context.MessageId);
            return;
        }

        Registrar(mensaje.EventId, await _handler.EjecutarAsync(
            new NotificarOfertaBecaEmitidaCommand(
                mensaje.EventId,
                mensaje.CorrelationId,
                p.BecaId,
                p.OfertaId,
                p.PostulacionId,
                p.ProgramaBecaId,
                p.PeriodoAcademicoId,
                p.FechaVencimientoAceptacion),
            context.CancellationToken));
    }

    public Task Consume(ConsumeContext<DesembolsoConfirmadoMensaje> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return ConsumirDesembolsoAsync(context.Message, exitoso: true, context.MessageId, context.CancellationToken);
    }

    public Task Consume(ConsumeContext<DesembolsoFallidoMensaje> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return ConsumirDesembolsoAsync(context.Message, exitoso: false, context.MessageId, context.CancellationToken);
    }

    public Task Consume(ConsumeContext<DesembolsosBecaSuspendidosMensaje> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return ProcesarRevisionAsync(context.Message, reanudada: false, context.CancellationToken);
    }

    public Task Consume(ConsumeContext<DesembolsosBecaReanudadosMensaje> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return ProcesarRevisionAsync(context.Message, reanudada: true, context.CancellationToken);
    }

    public Task Consume(ConsumeContext<PausaBecaAprobadaMensaje> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return ProcesarPausaAsync(context.Message, false, context.CancellationToken);
    }

    public Task Consume(ConsumeContext<BecaReactivadaTrasPausaMensaje> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return ProcesarPausaAsync(context.Message, true, context.CancellationToken);
    }

    private async Task ProcesarPausaAsync(SobreEventoBecas<RevisionPausaPayload> mensaje, bool reactivada, CancellationToken ct)
    {
        var p = mensaje.Payload ?? throw new ArgumentException("Falta la pausa.", nameof(mensaje));
        if (mensaje.Producer != "ms-bec" || mensaje.AggregateId != p.PausaId || p.PausaId == p.SuspensionId)
        {
            throw new ArgumentException("El sobre no corresponde a la pausa.", nameof(mensaje));
        }

        Registrar(mensaje.EventId, await _handler.EjecutarAsync(
            new ProcesarRevisionPausaCommand(mensaje.EventId, mensaje.CorrelationId, p.BecaId,
                p.PausaId, p.SuspensionId, p.FechaRevisionObligatoria, reactivada), ct));
    }

    private async Task ProcesarRevisionAsync(
        SobreEventoBecas<SuspensionBecaPayload> mensaje, bool reanudada, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(mensaje);
        var p = mensaje.Payload ?? throw new ArgumentException("Falta la suspensión.", nameof(mensaje));
        Registrar(mensaje.EventId, await _handler.EjecutarAsync(
            new ProcesarRevisionSuspensionCommand(mensaje.EventId, mensaje.CorrelationId,
                p.BecaId, p.SuspensionId, p.ProgramaBecaId, p.PeriodoAcademicoId,
                p.FechaRevisionProgramada, reanudada), ct));
    }

    public async Task Consume(ConsumeContext<RenovacionBecaSolicitadaMensaje> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var mensaje = context.Message;
        if (mensaje?.Payload is not { } p)
        {
            LogPayloadNulo(_logger, nameof(RenovacionBecaSolicitadaMensaje), context.MessageId);
            return;
        }

        Registrar(mensaje.EventId, await _handler.EjecutarAsync(
            new RegistrarRenovacionSolicitadaCommand(mensaje.EventId, mensaje.CorrelationId, p.BecaId),
            context.CancellationToken));
    }

    private async Task ConsumirDesembolsoAsync(
        SobreEventoBecas<DesembolsoPayload>? mensaje,
        bool exitoso,
        Guid? messageId,
        CancellationToken ct)
    {
        if (mensaje?.Payload is not { } p)
        {
            LogPayloadNulo(_logger, "Desembolso", messageId);
            return;
        }

        Registrar(mensaje.EventId, await _handler.EjecutarAsync(
            new NotificarDesembolsoCommand(mensaje.EventId, mensaje.CorrelationId, p.BecaId, p.DesembolsoId, exitoso),
            ct));
    }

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

    [LoggerMessage(EventId = 3281, Level = LogLevel.Warning, Message = "{Tipo} descartado por payload nulo (MessageId {MessageId}).")]
    private static partial void LogPayloadNulo(ILogger logger, string tipo, Guid? messageId);

    [LoggerMessage(EventId = 3282, Level = LogLevel.Information, Message = "Hito del becario deduplicado por EventId {EventId}.")]
    private static partial void LogDuplicado(ILogger logger, Guid eventId);

    [LoggerMessage(EventId = 3283, Level = LogLevel.Warning, Message = "Hito del becario {EventId} procesado con advertencia {CodigoAdvertencia}.")]
    private static partial void LogAdvertencia(ILogger logger, Guid eventId, string codigoAdvertencia);
}
