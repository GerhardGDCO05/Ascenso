using Ascenso.Auditoria.Application.Auditoria.Comandos.RegistrarDecisionAuditada;
using Ascenso.Auditoria.Domain.Auditoria.Enums;
using Ascenso.Auditoria.Domain.Excepciones;
using Ascenso.Contratos.Auditoria;
using MassTransit;

namespace Ascenso.Auditoria.Infrastructure.Adapters.Mensajeria;

/// <summary>Registra bloqueos de seguridad, sin interpretarlos como operaciones autorizadas por OTP.</summary>
public sealed class EventoSeguridadOtpConsumidor(
    RegistrarDecisionAuditadaCommandHandler handler) : IConsumer<EventoSeguridadOtpMensaje>
{
    public async Task Consume(ConsumeContext<EventoSeguridadOtpMensaje> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var evento = context.Message;
        var datos = evento.Payload;
        if (evento.Producer != "ms-plt" || datos is null ||
            evento.AggregateId != datos.AutorizacionOtpId || evento.AggregateVersion < 1 ||
            datos.MotivoEvento is not ("OTP_BLOQUEADO_INTENTOS_FALLIDOS" or "OTP_INTENTO_BAJO_BLOQUEO_VIGENTE"))
        {
            throw new DecisionAuditadaInvalidaException("eventoSeguridadOtp", "evento de bloqueo OTP no válido");
        }

        var comando = new RegistrarDecisionAuditadaCommand(
            evento.EventId, evento.CorrelationId, evento.Producer, evento.OccurredAt,
            datos.UsuarioId, "NO_INFORMADO", "Nombre no informado",
            TipoAccionAuditoria.SeguridadOtp, "AutorizacionOtp", datos.AutorizacionOtpId,
            null, "BLOQUEADA", datos.MotivoEvento);

        await handler.HandleAsync(comando, context.CancellationToken);
    }
}
