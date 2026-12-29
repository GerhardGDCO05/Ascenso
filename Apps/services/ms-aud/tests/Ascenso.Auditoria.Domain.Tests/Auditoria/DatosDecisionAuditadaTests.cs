using Ascenso.Auditoria.Domain.Auditoria.Enums;
using Ascenso.Auditoria.Domain.Auditoria.ObjetosValor;
using Ascenso.Auditoria.Domain.Excepciones;

namespace Ascenso.Auditoria.Domain.Tests.Auditoria;

public sealed class DatosDecisionAuditadaTests
{
    [Fact]
    public void Debe_NormalizarLaFechaAUtc_Cuando_LaDecisionEsValida()
    {
        var datos = DecisionesDePrueba.Suspension();

        Assert.Equal(DecisionesDePrueba.Fecha.ToUniversalTime(), datos.FechaHoraExacta);
        Assert.Equal(TimeSpan.Zero, datos.FechaHoraExacta.Offset);
    }

    [Fact]
    public void Debe_TruncarLaFechaAMicrosegundos_Cuando_TraePrecisionMayorQueLaDePostgreSql()
    {
        var fechaConTicks = new DateTimeOffset(2026, 11, 30, 14, 0, 0, TimeSpan.Zero).AddTicks(1_234_567);

        var datos = new DatosDecisionAuditada(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "ms-bec",
            fechaConTicks,
            Guid.NewGuid(),
            "COORDINADOR_PROGRAMA",
            "Coordinador de Prueba",
            TipoAccionAuditoria.Aprobacion,
            "Postulacion",
            Guid.NewGuid(),
            "EN_EVALUACION",
            "OTORGADA",
            "Puntaje dentro de la línea de corte.");

        Assert.Equal(fechaConTicks.AddTicks(-7), datos.FechaHoraExacta);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Debe_RechazarLaDecision_Cuando_NoTieneJustificacion(string motivo)
    {
        var excepcion = Assert.Throws<DecisionAuditadaInvalidaException>(
            () => DecisionesDePrueba.Suspension(motivo: motivo));

        Assert.Equal("motivoJustificado", excepcion.Campo);
        Assert.Equal(DecisionAuditadaInvalidaException.CodigoError, excepcion.Codigo);
        Assert.Equal(400, excepcion.EstadoHttp);
    }

    [Fact]
    public void Debe_RechazarLaDecision_Cuando_LaJustificacionSuperaElMaximo()
    {
        var motivo = new string('x', DatosDecisionAuditada.LongitudMaximaJustificacion + 1);

        var excepcion = Assert.Throws<DecisionAuditadaInvalidaException>(
            () => DecisionesDePrueba.Suspension(motivo: motivo));

        Assert.Equal("motivoJustificado", excepcion.Campo);
    }

    [Fact]
    public void Debe_RechazarLaDecision_Cuando_NoTieneUsuarioResolutor()
    {
        var excepcion = Assert.Throws<DecisionAuditadaInvalidaException>(
            () => new DatosDecisionAuditada(
                Guid.NewGuid(),
                Guid.NewGuid(),
                "ms-bec",
                DecisionesDePrueba.Fecha,
                Guid.Empty,
                "COORDINADOR_PROGRAMA",
                "Coordinador de Prueba",
                TipoAccionAuditoria.Revocacion,
                "Beca",
                Guid.NewGuid(),
                "ACTIVA",
                "REVOCADA",
                "Incumplimiento grave del compromiso."));

        Assert.Equal("usuarioAutorId", excepcion.Campo);
    }

    [Fact]
    public void Debe_RechazarLaDecision_Cuando_NoTieneEventoDeOrigen()
    {
        var excepcion = Assert.Throws<DecisionAuditadaInvalidaException>(
            () => DecisionesDePrueba.Suspension(eventoOrigenId: Guid.Empty));

        Assert.Equal("eventoOrigenId", excepcion.Campo);
    }

    [Fact]
    public void Debe_RechazarLaDecision_Cuando_ElTipoDeAccionNoExiste()
    {
        var excepcion = Assert.Throws<DecisionAuditadaInvalidaException>(
            () => new DatosDecisionAuditada(
                Guid.NewGuid(),
                Guid.NewGuid(),
                "ms-bec",
                DecisionesDePrueba.Fecha,
                Guid.NewGuid(),
                "COORDINADOR_PROGRAMA",
                "Coordinador de Prueba",
                (TipoAccionAuditoria)999,
                "Beca",
                Guid.NewGuid(),
                null,
                "ACTIVA",
                "Activación tras firma del compromiso."));

        Assert.Equal("tipoAccion", excepcion.Campo);
    }

    [Fact]
    public void Debe_ConservarLosValoresDelEnumerado_Cuando_SeDefinenLosTiposDeAccion()
    {
        var nombres = Enum.GetNames<TipoAccionAuditoria>();

        Assert.Equal(
            ["Aprobacion", "Rechazo", "Otorgamiento", "Activacion", "Suspension", "Reanudacion", "Revocacion", "Renovacion", "CierreOferta", "Administracion", "SeguridadOtp"],
            nombres);
    }
}
