using Ascenso.Auditoria.Application.Historial.Comandos.RegistrarHechoHistorial;
using Ascenso.Auditoria.Domain.Excepciones;
using Ascenso.Auditoria.Infrastructure.Adapters.Mensajeria.Contratos.Becas;
using MassTransit;

namespace Ascenso.Auditoria.Infrastructure.Adapters.Mensajeria;

/// <summary>
/// Proyecta cada <c>HechoHistorialBecario</c> de MS-BEC en el historial del becario
/// (RF-28). El <c>eventId</c> del sobre evita duplicar hechos reenviados.
/// </summary>
public sealed class HechoHistorialBecarioConsumidor : IConsumer<HechoHistorialBecarioMensaje>
{
    private readonly RegistrarHechoHistorialCommandHandler _handler;

    public HechoHistorialBecarioConsumidor(RegistrarHechoHistorialCommandHandler handler)
    {
        _handler = handler ?? throw new ArgumentNullException(nameof(handler));
    }

    public async Task Consume(ConsumeContext<HechoHistorialBecarioMensaje> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var evento = context.Message;
        var hecho = evento.Payload
            ?? throw new HechoHistorialInvalidoException("payload", "es obligatorio");

        var comando = new RegistrarHechoHistorialCommand(
            evento.EventId,
            evento.CorrelationId,
            evento.OccurredAt,
            hecho.HistorialId,
            hecho.PostulanteEstudianteId,
            hecho.CadenaBecaId,
            hecho.BecaId,
            hecho.ProgramaBecaId,
            hecho.PeriodoAcademicoId,
            hecho.TipoEntidad,
            hecho.EntidadReferenciaId,
            hecho.EstadoAnterior,
            hecho.EstadoNuevo,
            hecho.UsuarioAutorId,
            hecho.MotivoJustificado,
            hecho.TieneJustificacionDetallada,
            hecho.AutorizacionOtpId,
            hecho.EstadoTerminalIrreversible);

        await _handler.HandleAsync(comando, context.CancellationToken);
    }
}
