using Ascenso.Auditoria.Application.Reportes.Financiero;
using Ascenso.Auditoria.Domain.Reportes.Financiero;
using Ascenso.Contratos.Auditoria;
using MassTransit;

namespace Ascenso.Auditoria.Infrastructure.Adapters.Mensajeria;

public sealed class MovimientoFinancieroConsumidor(ReporteFinancieroHandler handler)
    : IConsumer<EventoIntegracion<MovimientoFinancieroPrograma>>
{
    public Task Consume(ConsumeContext<EventoIntegracion<MovimientoFinancieroPrograma>> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var e = context.Message;
        var p = e.Payload;
        if (e.Version != 1 || e.Producer != "ms-prg" || p is null || e.AggregateId != p.ProgramaBecaId
            || e.CorrelationId == Guid.Empty)
        {
            throw new ArgumentException("Sobre financiero de MS-PRG inválido.", nameof(context));
        }

        return handler.ProyectarAsync(new CorteFinanciero(e.EventId, p.ProgramaBecaId, e.AggregateVersion,
            e.OccurredAt.ToUniversalTime().AddTicks(-(e.OccurredAt.Ticks % 10)), p.PeriodoAcademicoId, p.Moneda, p.TipoOperacion, p.TipoCierre, p.Monto,
            p.PresupuestoTotalAsignado, p.MontoDesembolsadoEjecutado, p.ComprometidoOfertasPendientes,
            p.ComprometidoBecasActivas, p.ComprometidoBecasSuspendidas, p.ReservasRenovacionEnCurso,
            p.PresupuestoDisponible, p.OfertasPendientes, p.BecasActivas, p.BecasSuspendidas, p.ReservasRenovacion,
            p.CupoTotal, p.CuposOcupadosActivos, p.CuposSuspendidos, p.CuposRetenidosEnOfertas), context.CancellationToken);
    }
}
