using Ascenso.Auditoria.Application.Indicadores.Comandos.ProyectarEventoIndicadorDireccion;
using Ascenso.Auditoria.Domain.Excepciones;
using Ascenso.Auditoria.Domain.Reportes.Enums;
using Ascenso.Auditoria.Infrastructure.Adapters.Mensajeria.Contratos.Becas;
using Ascenso.Contratos.Auditoria;
using MassTransit;

namespace Ascenso.Auditoria.Infrastructure.Adapters.Mensajeria;

/// <summary>
/// Consumidor de la cola dedicada <c>ms-aud.indicadores-direccion</c> (RF-40 / HU 40.1).
/// Escucha los 5 exchanges existentes en MS-AUD sin interferir con los 5 consumidores previos.
/// </summary>
public sealed class IndicadoresDireccionConsumidor :
    IConsumer<EventoIntegracion<HechoReportable>>,
    IConsumer<HechoHistorialBecarioMensaje>,
    IConsumer<ReporteAcademicoEntregadoMensaje>,
    IConsumer<EvaluacionPermanenciaRegistradaMensaje>,
    IConsumer<ConsecuenciaPermanenciaAplicadaMensaje>
{
    private readonly ProyectarEventoIndicadorDireccionCommandHandler _handler;

    public IndicadoresDireccionConsumidor(ProyectarEventoIndicadorDireccionCommandHandler handler)
    {
        _handler = handler ?? throw new ArgumentNullException(nameof(handler));
    }

    public async Task Consume(ConsumeContext<EventoIntegracion<HechoReportable>> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var evento = context.Message;
        var hecho = evento.Payload
            ?? throw new HechoReporteInvalidoException("payload", "es obligatorio");

        if (!CodigoTipoHechoReporte.TryDesdeCodigo(hecho.TipoHecho, out var tipo))
        {
            throw new HechoReporteInvalidoException("tipoHecho", $"'{hecho.TipoHecho}' no es un tipo de hecho válido");
        }

        await _handler.HandleAsync(
            new ProyectarHechoReportableIndicadorCommand(
                evento.EventId,
                evento.OccurredAt,
                evento.AggregateId,
                tipo,
                hecho.ProgramaBecaId,
                hecho.PeriodoAcademicoId,
                hecho.PostulanteEstudianteId,
                hecho.BecaId,
                hecho.Monto,
                hecho.Moneda),
            context.CancellationToken);
    }

    public async Task Consume(ConsumeContext<HechoHistorialBecarioMensaje> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var evento = context.Message;
        var hecho = evento.Payload
            ?? throw new HechoHistorialInvalidoException("payload", "es obligatorio");

        await _handler.HandleAsync(
            new ProyectarHechoHistorialBecaIndicadorCommand(
                evento.EventId,
                evento.OccurredAt,
                hecho.BecaId,
                hecho.ProgramaBecaId,
                hecho.PeriodoAcademicoId,
                hecho.PostulanteEstudianteId,
                hecho.TipoEntidad,
                hecho.EstadoNuevo),
            context.CancellationToken);
    }

    public async Task Consume(ConsumeContext<ReporteAcademicoEntregadoMensaje> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var sobre = context.Message;
        var reporte = PayloadAcademico(sobre);

        await _handler.HandleAsync(
            new ProyectarReporteAcademicoIndicadorCommand(
                sobre.EventId,
                sobre.OccurredAt,
                reporte.BecaId,
                reporte.PeriodoAcademicoId,
                reporte.EntregaTardia),
            context.CancellationToken);
    }

    public async Task Consume(ConsumeContext<EvaluacionPermanenciaRegistradaMensaje> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var sobre = context.Message;
        var evaluacion = PayloadAcademico(sobre);

        await _handler.HandleAsync(
            new ProyectarEvaluacionPermanenciaIndicadorCommand(
                sobre.EventId,
                sobre.OccurredAt,
                evaluacion.BecaId,
                evaluacion.CumpleCondiciones),
            context.CancellationToken);
    }

    public async Task Consume(ConsumeContext<ConsecuenciaPermanenciaAplicadaMensaje> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var sobre = context.Message;
        var consecuencia = PayloadAcademico(sobre);

        if (string.IsNullOrWhiteSpace(consecuencia.ConsecuenciaAplicada))
        {
            throw new HechoHistorialInvalidoException("consecuenciaAplicada", "es obligatorio");
        }

        await _handler.HandleAsync(
            new ProyectarConsecuenciaPermanenciaIndicadorCommand(
                sobre.EventId,
                sobre.OccurredAt,
                consecuencia.BecaId,
                consecuencia.ConsecuenciaAplicada),
            context.CancellationToken);
    }

    private static TPayload PayloadAcademico<TPayload>(SobrePausaBeca<TPayload> sobre)
        => sobre.Payload ?? throw new HechoHistorialInvalidoException("payload", "es obligatorio");
}
