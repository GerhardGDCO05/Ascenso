using Ascenso.Auditoria.Application.Historial.Comandos.RegistrarHitoPausa;
using Ascenso.Auditoria.Domain.Excepciones;
using Ascenso.Auditoria.Domain.Historial.ObjetosValor;
using Ascenso.Auditoria.Infrastructure.Adapters.Mensajeria.Contratos.Becas;
using MassTransit;

namespace Ascenso.Auditoria.Infrastructure.Adapters.Mensajeria;

/// <summary>
/// Proyecta en el historial del becario los hitos de pausa o aplazamiento de MS-BEC
/// (RF-27): solicitud, aprobación y reactivación. Cada <c>eventId</c> se registra una vez.
/// </summary>
public sealed class PausaBecaConsumidor :
    IConsumer<PausaBecaSolicitadaMensaje>,
    IConsumer<PausaBecaAprobadaMensaje>,
    IConsumer<BecaReactivadaTrasPausaMensaje>
{
    private readonly RegistrarHitoPausaCommandHandler _handler;

    public PausaBecaConsumidor(RegistrarHitoPausaCommandHandler handler)
    {
        _handler = handler ?? throw new ArgumentNullException(nameof(handler));
    }

    public async Task Consume(ConsumeContext<PausaBecaSolicitadaMensaje> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var pausa = Payload(context.Message);

        if (string.IsNullOrWhiteSpace(pausa.TipoPausa))
        {
            throw new HechoHistorialInvalidoException("tipoPausa", "es obligatorio");
        }

        await Registrar(context, context.Message, pausa.BecaId, pausa.PausaId, null, HitosPausaBeca.EstadoSolicitada, HitosPausaBeca.MotivoSolicitud(pausa.TipoPausa));
    }

    public async Task Consume(ConsumeContext<PausaBecaAprobadaMensaje> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var pausa = Payload(context.Message);

        // La aprobación puede venir de SOLICITADA o EN_REVISION; el contrato no lo informa.
        await Registrar(context, context.Message, pausa.BecaId, pausa.PausaId, null, HitosPausaBeca.EstadoAprobadaActiva, HitosPausaBeca.MotivoAprobacion);
    }

    public async Task Consume(ConsumeContext<BecaReactivadaTrasPausaMensaje> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var pausa = Payload(context.Message);

        await Registrar(context, context.Message, pausa.BecaId, pausa.PausaId, HitosPausaBeca.EstadoAprobadaActiva, HitosPausaBeca.EstadoReactivada, HitosPausaBeca.MotivoReactivacion);
    }

    private static TPayload Payload<TPayload>(SobrePausaBeca<TPayload> sobre)
        => sobre.Payload ?? throw new HechoHistorialInvalidoException("payload", "es obligatorio");

    private Task<bool> Registrar<TPayload>(
        ConsumeContext context,
        SobrePausaBeca<TPayload> sobre,
        Guid becaId,
        Guid pausaId,
        string? estadoAnterior,
        string estadoNuevo,
        string motivo)
        => _handler.HandleAsync(
            new RegistrarHitoPausaCommand(sobre.EventId, sobre.CorrelationId, sobre.OccurredAt, becaId, pausaId, estadoAnterior, estadoNuevo, motivo),
            context.CancellationToken);
}
