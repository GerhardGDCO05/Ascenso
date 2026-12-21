using Ascenso.Auditoria.Domain.Reportes.ObjetosValor;
using Ascenso.Auditoria.Domain.Reportes.Servicios;

namespace Ascenso.Auditoria.Domain.Tests.Reportes;

public sealed class GeneradorReporteImpactoTests
{
    private static readonly DateTimeOffset _corte = new(2026, 12, 21, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid _donante = Guid.NewGuid();
    private static readonly Guid _programa = Guid.NewGuid();
    private static readonly Guid _ingenieria = Guid.NewGuid();
    private static readonly Guid _derecho = Guid.NewGuid();

    [Fact]
    public void Debe_ConsolidarBecariosYEjecucion_Cuando_ElDonanteFinanciaUnPrograma()
    {
        var datos = Datos(
            Beca(_ingenieria, "RANGO_1", 15m, activa: true),
            Beca(_ingenieria, "RANGO_1", 17m, activa: true),
            Beca(_ingenieria, "RANGO_2", 16m, activa: false));

        var reporte = GeneradorReporteImpacto.Generar(datos, new HashSet<Guid>(), _corte);

        Assert.Equal(3, reporte.NumeroBecariosFinanciados);
        Assert.Equal(2, reporte.BecariosActivos);
        Assert.Equal(1, reporte.BecasFinalizadas);
        var usd = Assert.Single(reporte.Ejecucion);
        Assert.Equal(25m, usd.PorcentajeEjecucion);
        Assert.Equal(16m, reporte.PromedioAcademicoGeneral);
        Assert.Equal(_corte, reporte.FechaCorte);
        Assert.Equal([_programa], reporte.ProgramasFinanciados);
    }

    [Fact]
    public void Debe_AgruparEnOtros_Cuando_UnaCategoriaTieneMenosDeTresBecarios()
    {
        var datos = Datos(
            Beca(_ingenieria, "RANGO_1"),
            Beca(_ingenieria, "RANGO_1"),
            Beca(_ingenieria, "RANGO_1"),
            Beca(_derecho, "RANGO_2"));

        var reporte = GeneradorReporteImpacto.Generar(datos, new HashSet<Guid>(), _corte);

        Assert.Equal(
            [new CeldaAgregada(_ingenieria.ToString(), 3), new CeldaAgregada(GeneradorReporteImpacto.CategoriaOtros, 1)],
            reporte.DistribucionPorCarrera);
        Assert.DoesNotContain(reporte.DistribucionPorRangoIngreso, c => c.Categoria == "RANGO_2");
    }

    [Fact]
    public void Debe_OcultarElPromedio_Cuando_HayMenosDeTresBecariosConNotas()
    {
        var reporte = GeneradorReporteImpacto.Generar(
            Datos(Beca(_ingenieria, "RANGO_1", 19.5m), Beca(_ingenieria, "RANGO_1", null)),
            new HashSet<Guid>(),
            _corte);

        Assert.Null(reporte.PromedioAcademicoGeneral);
        Assert.Equal(1, reporte.BecariosConPromedio);
    }

    [Fact]
    public void Debe_IncluirSoloCasosConsentidos_Cuando_AlgunBecarioAutorizoAlDonante()
    {
        var consentida = Beca(_ingenieria, "RANGO_1", 18m);
        var datos = Datos(consentida, Beca(_ingenieria, "RANGO_1"), Beca(_derecho, "RANGO_2"));

        var reporte = GeneradorReporteImpacto.Generar(datos, new HashSet<Guid> { consentida.BecaId }, _corte);

        var caso = Assert.Single(reporte.CasosIndividuales);
        Assert.Equal(consentida.BecaId, caso.BecaId);
        Assert.Equal("RANGO_1", caso.RangoIngresoFamiliar);
        Assert.True(reporte.IncluyeCasosIndividualesConConsentimiento);
    }

    [Fact]
    public void Debe_NoIncluirCasosIndividuales_Cuando_NadieDioConsentimiento()
    {
        var reporte = GeneradorReporteImpacto.Generar(Datos(Beca(_ingenieria, "RANGO_1")), new HashSet<Guid>(), _corte);

        Assert.Empty(reporte.CasosIndividuales);
        Assert.False(reporte.IncluyeCasosIndividualesConConsentimiento);
    }

    [Fact]
    public void Debe_MarcarSinDato_Cuando_LaCategoriaNoSeConoce()
    {
        var celdas = GeneradorReporteImpacto.Agrupar([null, null, null]);

        Assert.Equal([new CeldaAgregada(GeneradorReporteImpacto.CategoriaSinDato, 3)], celdas);
    }

    private static DatosImpactoDonante Datos(params BecaFinanciada[] becas)
        => new(_donante, [_programa, _programa], [new MontoPorMoneda("USD", 1_000m)], [new MontoPorMoneda("USD", 250m)], becas);

    private static BecaFinanciada Beca(Guid carrera, string rango, decimal? promedio = 15m, bool activa = true)
        => new(Guid.NewGuid(), _programa, null, carrera, rango, promedio, activa);
}
