using Ascenso.Auditoria.Application.Auditoria.Comandos.RegistrarDecisionAuditada;
using Ascenso.Auditoria.Domain.Auditoria.Enums;
using Ascenso.Auditoria.Domain.Excepciones;
using Ascenso.Contratos.Auditoria;
using MassTransit;

namespace Ascenso.Auditoria.Infrastructure.Adapters.Mensajeria;

/// <summary>
/// Recibe cada <see cref="DecisionAuditable"/> publicada por otro microservicio y
/// la registra en la bitácora (HU-35A). El <c>eventId</c> del sobre se usa como
/// <c>EventoOrigenId</c>, por lo que un reenvío no crea un segundo registro.
/// </summary>
public sealed class DecisionAuditableConsumidor : IConsumer<EventoIntegracion<DecisionAuditable>>
{
    private readonly RegistrarDecisionAuditadaCommandHandler _handler;

    public DecisionAuditableConsumidor(RegistrarDecisionAuditadaCommandHandler handler)
    {
        _handler = handler ?? throw new ArgumentNullException(nameof(handler));
    }

    public async Task Consume(ConsumeContext<EventoIntegracion<DecisionAuditable>> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var evento = context.Message;
        var decision = evento.Payload
            ?? throw new DecisionAuditadaInvalidaException("payload", "es obligatorio");

        if (!CodigoTipoAccionAuditoria.TryDesdeCodigo(decision.TipoAccion, out var tipoAccion))
        {
            throw new DecisionAuditadaInvalidaException("tipoAccion", $"'{decision.TipoAccion}' no es un tipo de decisión válido");
        }

        if (tipoAccion == TipoAccionAuditoria.SeguridadOtp ||
            (tipoAccion == TipoAccionAuditoria.Administracion && evento.Producer != "ms-plt"))
        {
            throw new DecisionAuditadaInvalidaException("tipoAccion", "canal o productor no autorizado para la acción");
        }

        var comando = new RegistrarDecisionAuditadaCommand(
            evento.EventId,
            evento.CorrelationId,
            evento.Producer,
            decision.FechaHoraDecision,
            decision.UsuarioAutorId,
            decision.RolAutor,
            decision.NombreAutor,
            tipoAccion,
            decision.EntidadAfectada,
            decision.IdEntidadAfectada,
            decision.EstadoAnterior,
            decision.EstadoNuevo,
            decision.MotivoJustificado,
            decision.PostulanteEstudianteId,
            decision.BecaId,
            decision.ProgramaBecaId,
            decision.OperacionCriticaConOtp);

        await _handler.HandleAsync(comando, context.CancellationToken);
    }
}
