using Ascenso.Auditoria.Domain.Excepciones;
using Ascenso.Auditoria.Domain.Reportes.Agregados;
using Ascenso.Auditoria.Domain.Reportes.Enums;

namespace Ascenso.Auditoria.Domain.Tests.Reportes;

public sealed class HechoReporteInstitucionalTests
{
    private static readonly DateTimeOffset _fecha = new(2026, 11, 3, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Debe_NormalizarMonedaYRedondearMonto_Cuando_ElHechoEsMonetario()
    {
        var hecho = Crear(TipoHechoReporte.DesembolsoConfirmado, monto: 150.456m, moneda: " usd ");

        Assert.Equal(150.46m, hecho.Monto);
        Assert.Equal("USD", hecho.Moneda);
        Assert.Equal(HechoReporteInstitucional.SistemaId, hecho.UsuarioAutorId);
    }

    [Fact]
    public void Debe_IgnorarMonto_Cuando_ElHechoNoEsMonetario()
    {
        var hecho = Crear(TipoHechoReporte.PostulacionRecibida, monto: 99m, moneda: "USD");

        Assert.Equal(0m, hecho.Monto);
        Assert.Null(hecho.Moneda);
    }

    [Theory]
    [InlineData(null, "USD", "monto")]
    [InlineData(0, "USD", "monto")]
    [InlineData(-5, "USD", "monto")]
    [InlineData(10, null, "moneda")]
    [InlineData(10, "DOLAR", "moneda")]
    [InlineData(10, "U1D", "moneda")]
    public void Debe_Rechazar_Cuando_ElHechoMonetarioEsInvalido(int? monto, string? moneda, string campo)
    {
        var excepcion = Assert.Throws<HechoReporteInvalidoException>(
            () => Crear(TipoHechoReporte.PresupuestoAsignado, monto: monto, moneda: moneda));

        Assert.Equal(campo, excepcion.Campo);
        Assert.Equal(HechoReporteInvalidoException.CodigoError, excepcion.Codigo);
    }

    [Fact]
    public void Debe_Rechazar_Cuando_UnaPostulacionNoTraePostulante()
    {
        var excepcion = Assert.Throws<HechoReporteInvalidoException>(
            () => Crear(TipoHechoReporte.PostulacionRecibida, postulante: Guid.Empty));

        Assert.Equal("postulanteEstudianteId", excepcion.Campo);
    }

    [Theory]
    [InlineData(TipoHechoReporte.BecaActivada)]
    [InlineData(TipoHechoReporte.BecaFinalizada)]
    public void Debe_Rechazar_Cuando_UnHechoDeBecaNoTraeBeca(TipoHechoReporte tipo)
    {
        var excepcion = Assert.Throws<HechoReporteInvalidoException>(() => Crear(tipo, beca: Guid.Empty));

        Assert.Equal("becaId", excepcion.Campo);
    }

    [Fact]
    public void Debe_Rechazar_Cuando_FaltaElPeriodo()
    {
        var excepcion = Assert.Throws<HechoReporteInvalidoException>(
            () => Crear(TipoHechoReporte.BecaActivada, periodo: Guid.Empty));

        Assert.Equal("periodoAcademicoId", excepcion.Campo);
    }

    [Theory]
    [InlineData(TipoHechoReporte.PostulacionRecibida, "POSTULACION_RECIBIDA")]
    [InlineData(TipoHechoReporte.BecaActivada, "BECA_ACTIVADA")]
    [InlineData(TipoHechoReporte.BecaFinalizada, "BECA_FINALIZADA")]
    [InlineData(TipoHechoReporte.PresupuestoAsignado, "PRESUPUESTO_ASIGNADO")]
    [InlineData(TipoHechoReporte.DesembolsoConfirmado, "DESEMBOLSO_CONFIRMADO")]
    [InlineData(TipoHechoReporte.DesembolsoRevertido, "DESEMBOLSO_REVERTIDO")]
    public void Debe_TraducirElCodigoEnAmbosSentidos_Cuando_ElTipoEsValido(TipoHechoReporte tipo, string codigo)
    {
        Assert.Equal(codigo, tipo.ACodigo());
        Assert.True(CodigoTipoHechoReporte.TryDesdeCodigo(codigo.ToLowerInvariant(), out var traducido));
        Assert.Equal(tipo, traducido);
    }

    [Fact]
    public void Debe_NoReconocerElCodigo_Cuando_NoExiste()
    {
        Assert.False(CodigoTipoHechoReporte.TryDesdeCodigo("OTRO", out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => CodigoTipoHechoReporte.DesdeCodigo("OTRO"));
    }

    private static HechoReporteInstitucional Crear(
        TipoHechoReporte tipo,
        Guid? postulante = null,
        Guid? beca = null,
        Guid? periodo = null,
        decimal? monto = 100m,
        string? moneda = "USD")
        => HechoReporteInstitucional.Registrar(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "ms-bec",
            tipo,
            _fecha,
            Guid.NewGuid(),
            periodo ?? Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            postulante ?? Guid.NewGuid(),
            beca ?? Guid.NewGuid(),
            monto,
            moneda,
            _fecha.AddSeconds(2));
}
