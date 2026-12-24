using Ascenso.Auditoria.Application.Historial.Comandos.RegistrarHitoAcademico;
using Ascenso.Auditoria.Domain.Excepciones;
using Ascenso.Auditoria.Domain.Historial.ObjetosValor;
using Ascenso.Auditoria.Infrastructure.Adapters.Mensajeria.Contratos.Becas;
using MassTransit;

namespace Ascenso.Auditoria.Infrastructure.Adapters.Mensajeria;

/// <summary>
/// Proyecta en el historial del becario los hitos de seguimiento académico de MS-BEC: entrega
/// del reporte, evaluación de permanencia y consecuencia aplicada. Cada <c>eventId</c> se
/// registra una vez. No cambia el estado vigente de la beca: eso llega como hecho <c>BECA</c>.
/// </summary>
public sealed class SeguimientoAcademicoConsumidor :
    IConsumer<ReporteAcademicoEntregadoMensaje>,
    IConsumer<EvaluacionPermanenciaRegistradaMensaje>,
    IConsumer<ConsecuenciaPermanenciaAplicadaMensaje>
{
    private readonly RegistrarHitoAcademicoCommandHandler _handler;

    public SeguimientoAcademicoConsumidor(RegistrarHitoAcademicoCommandHandler handler)
    {
        _handler = handler ?? throw new ArgumentNullException(nameof(handler));
    }

    public async Task Consume(ConsumeContext<ReporteAcademicoEntregadoMensaje> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var sobre = context.Message;
        var reporte = Payload(sobre);

        await _handler.HandleAsync(
            new RegistrarHitoAcademicoCommand(
                sobre.EventId,
                sobre.CorrelationId,
                sobre.OccurredAt,
                reporte.BecaId,
                HitosSeguimientoAcademico.TipoEntidadReporte,
                reporte.ReporteAcademicoId,
                null,
                HitosSeguimientoAcademico.EstadoEntregado,
                HitosSeguimientoAcademico.MotivoEntrega(reporte.EntregaTardia),
                reporte.PeriodoAcademicoId),
            context.CancellationToken);
    }

    public async Task Consume(ConsumeContext<EvaluacionPermanenciaRegistradaMensaje> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var sobre = context.Message;
        var evaluacion = Payload(sobre);

        await _handler.HandleAsync(
            new RegistrarHitoAcademicoCommand(
                sobre.EventId,
                sobre.CorrelationId,
                sobre.OccurredAt,
                evaluacion.BecaId,
                HitosSeguimientoAcademico.TipoEntidadEvaluacion,
                evaluacion.EvaluacionPermanenciaId,
                null,
                HitosSeguimientoAcademico.EstadoEvaluacion(evaluacion.CumpleCondiciones),
                HitosSeguimientoAcademico.MotivoEvaluacion(evaluacion.ConsecuenciaRecomendada)),
            context.CancellationToken);
    }

    public async Task Consume(ConsumeContext<ConsecuenciaPermanenciaAplicadaMensaje> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var sobre = context.Message;
        var consecuencia = Payload(sobre);

        if (string.IsNullOrWhiteSpace(consecuencia.ConsecuenciaAplicada))
        {
            throw new HechoHistorialInvalidoException("consecuenciaAplicada", "es obligatorio");
        }

        // Solo se aplica una consecuencia sobre una evaluación que no cumplió condiciones.
        await _handler.HandleAsync(
            new RegistrarHitoAcademicoCommand(
                sobre.EventId,
                sobre.CorrelationId,
                sobre.OccurredAt,
                consecuencia.BecaId,
                HitosSeguimientoAcademico.TipoEntidadEvaluacion,
                consecuencia.EvaluacionPermanenciaId,
                HitosSeguimientoAcademico.EstadoNoCumpleCondiciones,
                HitosSeguimientoAcademico.EstadoConsecuenciaAplicada,
                HitosSeguimientoAcademico.MotivoConsecuencia(consecuencia.ConsecuenciaAplicada)),
            context.CancellationToken);
    }

    private static TPayload Payload<TPayload>(SobrePausaBeca<TPayload> sobre)
        => sobre.Payload ?? throw new HechoHistorialInvalidoException("payload", "es obligatorio");
}
