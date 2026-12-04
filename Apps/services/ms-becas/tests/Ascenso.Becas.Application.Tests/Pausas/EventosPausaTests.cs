using Ascenso.Becas.Application.IntegracionEventos;
using Ascenso.Becas.Domain.Enums;
using Ascenso.Becas.Domain.Pausas.Eventos;

namespace Ascenso.Becas.Application.Tests.Pausas;

public sealed class EventosPausaTests
{
    [Fact]
    public void MapeaLosTresHechosSinMotivoNiDocumento()
    {
        var pausaId = Guid.CreateVersion7();
        var becaId = Guid.CreateVersion7();
        var suspensionId = Guid.CreateVersion7();
        var reporteId = Guid.CreateVersion7();
        var evaluacionId = Guid.CreateVersion7();
        var correlacionId = Guid.CreateVersion7();
        var fecha = DateTimeOffset.UtcNow;

        var solicitud = Assert.IsType<EventoIntegracion<PausaBecaSolicitada>>(
            MapeadorEventosIntegracion.Mapear(new PausaBecaSolicitadaEvento(
                pausaId, becaId, TipoPausa.Pausa, 1,
                new DateOnly(2026, 11, 15), new DateOnly(2026, 12, 15),
                correlacionId, fecha), 1));
        var aprobacion = Assert.IsType<EventoIntegracion<PausaBecaAprobada>>(
            MapeadorEventosIntegracion.Mapear(new PausaBecaAprobadaEvento(
                pausaId, becaId, suspensionId, new DateOnly(2026, 12, 1),
                correlacionId, fecha), 2));
        var reactivacion = Assert.IsType<EventoIntegracion<BecaReactivadaTrasPausa>>(
            MapeadorEventosIntegracion.Mapear(new BecaReactivadaTrasPausaEvento(
                pausaId, becaId, suspensionId, reporteId, evaluacionId,
                correlacionId, fecha), 3));

        Assert.Equal(pausaId, solicitud.AggregateId);
        Assert.Equal("PAUSA", solicitud.Payload.TipoPausa);
        Assert.Equal(correlacionId, solicitud.CorrelationId);
        Assert.Equal(suspensionId, aprobacion.Payload.SuspensionId);
        Assert.Equal(reporteId, reactivacion.Payload.ReporteAcademicoId);
        Assert.Equal(evaluacionId, reactivacion.Payload.EvaluacionPermanenciaId);
        Assert.Equal(3, reactivacion.AggregateVersion);
    }
}
