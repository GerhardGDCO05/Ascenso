using Ascenso.Auditoria.Domain.Excepciones;
using Ascenso.Auditoria.Domain.Reportes.Agregados;
using Ascenso.Auditoria.Domain.Reportes.Enums;

namespace Ascenso.Auditoria.Domain.Tests.Reportes;

/// <summary>
/// Hechos de reportería nuevos del reporte de impacto a donantes (HU-33A).
/// </summary>
public sealed class HechoReporteImpactoTests
{
    private static readonly DateTimeOffset _fecha = new(2026, 12, 21, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Debe_GuardarElDonante_Cuando_SeAsignaUnFondo()
    {
        var donante = Guid.NewGuid();

        var hecho = Registrar(TipoHechoReporte.FondoDonanteAsignado, monto: 5_000m, donanteId: donante);

        Assert.Equal(donante, hecho.DonanteId);
        Assert.Equal(5_000m, hecho.Monto);
        Assert.Equal("FONDO_DONANTE_ASIGNADO", hecho.TipoHecho.ACodigo());
    }

    [Fact]
    public void Debe_Rechazar_Cuando_ElFondoNoTraeDonante()
    {
        var excepcion = Assert.Throws<HechoReporteInvalidoException>(() => Registrar(TipoHechoReporte.FondoDonanteAsignado, monto: 5_000m));

        Assert.Equal("donanteId", excepcion.Campo);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(20.01)]
    public void Debe_Rechazar_Cuando_ElPromedioSaleDeLaEscala(double promedio)
    {
        var excepcion = Assert.Throws<HechoReporteInvalidoException>(
            () => Registrar(TipoHechoReporte.ResultadoAcademicoRegistrado, becaId: Guid.NewGuid(), promedio: (decimal)promedio));

        Assert.Equal("promedioAcademico", excepcion.Campo);
    }

    [Fact]
    public void Debe_RedondearElPromedio_Cuando_SeRegistraUnResultadoAcademico()
    {
        var hecho = Registrar(TipoHechoReporte.ResultadoAcademicoRegistrado, becaId: Guid.NewGuid(), promedio: 16.456m);

        Assert.Equal(16.46m, hecho.PromedioAcademico);
    }

    [Fact]
    public void Debe_NormalizarElRango_Cuando_LaBecaSeActivaConRangoDeIngreso()
    {
        var hecho = Registrar(TipoHechoReporte.BecaActivada, becaId: Guid.NewGuid(), rango: " rango_2 ");

        Assert.Equal("RANGO_2", hecho.RangoIngresoFamiliar);
    }

    [Theory]
    [InlineData("1500.00")]
    [InlineData("1500")]
    [InlineData("USD 1500")]
    public void Debe_RechazarElIngresoExacto_Cuando_ElRangoTraeUnMonto(string rango)
    {
        var excepcion = Assert.Throws<HechoReporteInvalidoException>(
            () => Registrar(TipoHechoReporte.BecaActivada, becaId: Guid.NewGuid(), rango: rango));

        Assert.Equal("rangoIngresoFamiliar", excepcion.Campo);
    }

    private static HechoReporteInstitucional Registrar(
        TipoHechoReporte tipo,
        Guid? becaId = null,
        decimal? monto = null,
        Guid? donanteId = null,
        string? rango = null,
        decimal? promedio = null)
        => HechoReporteInstitucional.Registrar(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "ms-prueba",
            tipo,
            _fecha,
            Guid.NewGuid(),
            Guid.NewGuid(),
            null,
            null,
            null,
            becaId,
            monto,
            monto is null ? null : "USD",
            _fecha,
            donanteId,
            rango,
            promedio);
}
