using Ascenso.Becas.Domain.Enums;
using Ascenso.Becas.Domain.Excepciones;
using Ascenso.Becas.Domain.Otorgamiento.ValueObjects;
using Ascenso.Becas.Domain.Pausas.Agregados;
using Ascenso.Becas.Domain.Pausas.Datos;

namespace Ascenso.Becas.Domain.Tests.Pausas;

public sealed class PausaAplazamientoTests
{
    private static readonly DateTimeOffset _fecha =
        new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void SolicitarConservaDatosSoporteYAunNoSuspendeBeca()
    {
        var datos = Datos();
        var contexto = Contexto();

        var pausa = PausaAplazamiento.Solicitar(datos, 2, contexto);

        Assert.Equal(7, pausa.Id.Version);
        Assert.Equal(datos.NumeroSolicitud, pausa.NumeroSolicitud);
        Assert.Equal(datos.BecaId, pausa.BecaId);
        Assert.Equal(TipoPausa.Pausa, pausa.TipoPausa);
        Assert.Equal(EstadoPausa.Solicitada, pausa.Estado);
        Assert.Equal(contexto.UsuarioAutorId, pausa.SolicitadoPorUsuarioId);
        Assert.Equal(_fecha, pausa.FechaSolicitud);
        Assert.Equal(1, pausa.Version);
        Assert.Equal(new string('A', 64), pausa.HashDocumentoSoporteSha256);
        Assert.Null(pausa.FechaAprobacion);
        Assert.Null(pausa.FechaFinReal);
    }

    [Theory]
    [InlineData(null, 1)]
    [InlineData(0, 1)]
    [InlineData(1, 2)]
    public void FallaCerradaSinMaximoOSiSeExcede(int? maximo, int solicitada)
    {
        var datos = Datos() with { DuracionPeriodosSolicitada = solicitada };
        Assert.ThrowsAny<Exception>(() =>
            PausaAplazamiento.Solicitar(datos, maximo, Contexto()));
    }

    [Fact]
    public void RechazaFechasMotivoYSoporteInvalidos()
    {
        var datos = Datos();
        var contexto = Contexto();
        Assert.Throws<ArgumentException>(() => PausaAplazamiento.Solicitar(
            datos with { FechaFinEstimada = datos.FechaInicio.AddDays(-1) }, 2, contexto));
        Assert.Throws<ArgumentException>(() => PausaAplazamiento.Solicitar(
            datos with { Motivo = "corto" }, 2, contexto));
        Assert.Throws<ArgumentException>(() => PausaAplazamiento.Solicitar(
            datos with { HashDocumentoSoporteSha256 = "malo" }, 2, contexto));
        Assert.Throws<ArgumentException>(() => PausaAplazamiento.Solicitar(
            datos with { UrlDocumentoSoporteFirebase = "https://publico/soporte.pdf" }, 2, contexto));
    }

    [Fact]
    public void AprobarYReactivarExigenRevisionYEvaluacionPosteriorFavorable()
    {
        var pausa = PausaAplazamiento.Solicitar(Datos(), 2, Contexto());
        var coordinador = Contexto();
        Assert.Throws<TransicionEstadoInvalidaException>(() =>
            pausa.Aprobar("Motivo aceptado", "Nuevo reporte", new DateOnly(2026, 12, 15), coordinador));

        pausa.IniciarRevision(coordinador);
        Assert.Throws<ArgumentException>(() =>
            pausa.Aprobar("Motivo aceptado", "Nuevo reporte", new DateOnly(2027, 2, 1), coordinador));
        Assert.Equal(EstadoPausa.EnRevision, pausa.Estado);
        pausa.Aprobar("Motivo aceptado", "Nuevo reporte", new DateOnly(2026, 12, 15), coordinador);
        Assert.Equal(EstadoPausa.AprobadaActiva, pausa.Estado);
        Assert.Equal(coordinador.UsuarioAutorId, pausa.AprobadoPorCoordinadorId);
        Assert.Equal(_fecha, pausa.FechaAprobacion);
        pausa.VincularSuspension(Guid.CreateVersion7(), coordinador);

        var reporteId = Guid.CreateVersion7();
        var evaluacionId = Guid.CreateVersion7();
        var reactivacion = Contexto(_fecha.AddMonths(1));
        Assert.Throws<InvalidOperationException>(() => pausa.Reactivar(
            reporteId, evaluacionId, _fecha.AddDays(1), false,
            new DateOnly(2026, 12, 29), reactivacion));
        Assert.Throws<InvalidOperationException>(() => pausa.Reactivar(
            reporteId, evaluacionId, _fecha, true,
            new DateOnly(2026, 12, 29), reactivacion));

        pausa.Reactivar(reporteId, evaluacionId, _fecha.AddDays(1), true,
            new DateOnly(2026, 12, 29), reactivacion);
        Assert.Equal(EstadoPausa.Reactivada, pausa.Estado);
        Assert.Equal(reporteId, pausa.ReporteAcademicoReactivacionId);
        Assert.Equal(evaluacionId, pausa.EvaluacionPermanenciaReactivacionId);
        Assert.Equal(new DateOnly(2026, 12, 29), pausa.FechaFinReal);
        Assert.Throws<TransicionEstadoInvalidaException>(() => pausa.Reactivar(
            reporteId, evaluacionId, _fecha.AddDays(1), true,
            new DateOnly(2026, 12, 29), reactivacion));
    }

    [Fact]
    public void RechazoEsTerminalYNoInventaAprobador()
    {
        var pausa = PausaAplazamiento.Solicitar(Datos(), 2, Contexto());
        pausa.IniciarRevision(Contexto());
        pausa.Rechazar("No procede según el programa", Contexto());

        Assert.Equal(EstadoPausa.Rechazada, pausa.Estado);
        Assert.Null(pausa.AprobadoPorCoordinadorId);
        Assert.Null(pausa.FechaAprobacion);
        Assert.Throws<TransicionEstadoInvalidaException>(() =>
            pausa.IniciarRevision(Contexto()));
    }

    private static DatosSolicitudPausa Datos()
        => new("PAU-2026-001", Guid.CreateVersion7(), TipoPausa.Pausa,
            "Licencia médica temporal", new DateOnly(2026, 11, 29),
            new DateOnly(2027, 1, 29), 1, "gs://ascenso/becas/soporte.pdf",
            new string('a', 64), 1024, "application/pdf");

    private static ContextoOperacion Contexto(DateTimeOffset? fecha = null)
        => new(Guid.CreateVersion7(), Guid.CreateVersion7(), fecha ?? _fecha);
}
