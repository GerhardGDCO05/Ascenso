using System.Text.Json;
using Ascenso.Becas.Application.IntegracionEventos;
using Ascenso.Becas.Domain.Otorgamiento.Eventos;
using Ascenso.Becas.Domain.Pausas.Eventos;

namespace Ascenso.Becas.Application.Tests.IntegracionEventos;

public sealed class PlazosLocalesTests
{
    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web);

    [Fact]
    public void SuspensionDirectaPublicaFechaRealYReanudacionCierraLaMismaReferencia()
    {
        var becaId = Guid.CreateVersion7();
        var suspensionId = Guid.CreateVersion7();
        var programaId = Guid.CreateVersion7();
        var periodoId = Guid.CreateVersion7();
        var correlacionId = Guid.CreateVersion7();
        var fecha = DateTimeOffset.UtcNow;
        var revision = new DateOnly(2026, 12, 15);
        var apertura = new DesembolsosBecaSuspendidosEvento(becaId,
            suspensionId, programaId, periodoId, 1500m, correlacionId, fecha,
            revision);
        var cierre = new DesembolsosBecaReanudadosEvento(becaId,
            suspensionId, programaId, periodoId, 1500m, correlacionId,
            fecha.AddDays(1));

        var mensajeApertura = Assert.IsType<EventoIntegracion<DesembolsosBecaSuspendidos>>(
            MapeadorEventosIntegracion.Mapear(apertura));
        var mensajeCierre = Assert.IsType<EventoIntegracion<DesembolsosBecaReanudados>>(
            MapeadorEventosIntegracion.Mapear(cierre));

        Assert.Equal(revision, mensajeApertura.Payload.FechaRevisionProgramada);
        Assert.Equal(suspensionId, mensajeApertura.Payload.SuspensionId);
        Assert.Equal(suspensionId, mensajeCierre.Payload.SuspensionId);
        Assert.Equal(apertura.EventId, mensajeApertura.EventId);
        Assert.Equal(cierre.EventId, mensajeCierre.EventId);
        Assert.NotEqual(mensajeApertura.EventId, mensajeCierre.EventId);
        Assert.Equal(JsonSerializer.Serialize(mensajeApertura, _json),
            JsonSerializer.Serialize(MapeadorEventosIntegracion.Mapear(apertura), _json));
        AssertSinDatosPersonales(mensajeApertura);
        AssertSinDatosPersonales(mensajeCierre);
    }

    [Fact]
    public void SuspensionIndefinidaNoPublicaFechaInventada()
    {
        var evento = new DesembolsosBecaSuspendidosEvento(
            Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), 100m, Guid.CreateVersion7(),
            DateTimeOffset.UtcNow);

        var mensaje = Assert.IsType<EventoIntegracion<DesembolsosBecaSuspendidos>>(
            MapeadorEventosIntegracion.Mapear(evento));

        Assert.Null(mensaje.Payload.FechaRevisionProgramada);
    }

    [Fact]
    public void PausaUsaSuReferenciaYFechaDeRevisionSinDuplicarLaSuspension()
    {
        var pausaId = Guid.CreateVersion7();
        var becaId = Guid.CreateVersion7();
        var suspensionId = Guid.CreateVersion7();
        var correlacionId = Guid.CreateVersion7();
        var fecha = DateTimeOffset.UtcNow;
        var revision = new DateOnly(2026, 12, 15);
        var apertura = new PausaBecaAprobadaEvento(pausaId, becaId,
            suspensionId, revision, correlacionId, fecha);
        var cierre = new BecaReactivadaTrasPausaEvento(pausaId, becaId,
            suspensionId, Guid.CreateVersion7(), Guid.CreateVersion7(),
            correlacionId, fecha.AddDays(1));

        var mensajeApertura = Assert.IsType<EventoIntegracion<PausaBecaAprobada>>(
            MapeadorEventosIntegracion.Mapear(apertura));
        var mensajeCierre = Assert.IsType<EventoIntegracion<BecaReactivadaTrasPausa>>(
            MapeadorEventosIntegracion.Mapear(cierre));

        Assert.Equal(pausaId, mensajeApertura.Payload.PausaId);
        Assert.Equal(pausaId, mensajeCierre.Payload.PausaId);
        Assert.Equal(revision, mensajeApertura.Payload.FechaRevisionObligatoria);
        Assert.Equal(mensajeApertura.EventId,
            Assert.IsType<EventoIntegracion<PausaBecaAprobada>>(
                MapeadorEventosIntegracion.Mapear(apertura)).EventId);
        Assert.Equal(mensajeCierre.EventId,
            Assert.IsType<EventoIntegracion<BecaReactivadaTrasPausa>>(
                MapeadorEventosIntegracion.Mapear(cierre)).EventId);
        AssertSinDatosPersonales(mensajeApertura);
        AssertSinDatosPersonales(mensajeCierre);
    }

    private static void AssertSinDatosPersonales<T>(EventoIntegracion<T> mensaje)
    {
        var serializado = JsonSerializer.Serialize(mensaje, _json);
        Assert.DoesNotContain("usuarioDestinatarioId", serializado,
            StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("postulanteEstudianteId", serializado,
            StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("correo", serializado,
            StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("documento", serializado,
            StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("motivo", serializado,
            StringComparison.OrdinalIgnoreCase);
    }
}
