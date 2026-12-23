using Ascenso.Auditoria.Domain.AuditoriaExterna.Agregados;
using Ascenso.Auditoria.Domain.AuditoriaExterna.ObjetosValor;
using Ascenso.Auditoria.Domain.AuditoriaExterna.Servicios;
using Ascenso.Auditoria.Domain.Excepciones;
using Ascenso.Auditoria.Domain.Reportes.Enums;

namespace Ascenso.Auditoria.Domain.Tests.AuditoriaExterna;

public sealed class PaqueteAuditoriaTests
{
    private static readonly DateTimeOffset _corte = new(2026, 12, 21, 15, 0, 0, TimeSpan.Zero);
    private static readonly Guid _beca1 = Guid.NewGuid();
    private static readonly Guid _beca2 = Guid.NewGuid();

    [Fact]
    public void Debe_CalcularTotalesPorMonedaYNetoPorBeca_Cuando_SeResume()
    {
        var resumen = ConsolidadorPaqueteAuditoria.Resumir(Datos(), _corte);

        var usd = Assert.Single(resumen.Totales, t => t.Moneda == "USD");
        Assert.Equal(5000m, usd.PresupuestoAsignado);
        Assert.Equal(3000m, usd.AportesDonantes);
        Assert.Equal(700m, usd.DesembolsadoConfirmado);
        Assert.Equal(100m, usd.DesembolsadoRevertido);
        Assert.Equal(600m, usd.Neto);
        Assert.Equal(50m, Assert.Single(resumen.Totales, t => t.Moneda == "VES").Neto);
        Assert.Equal(300m, Assert.Single(resumen.NetosPorBeca, n => n.BecaId == _beca1 && n.Moneda == "USD").Neto);
        Assert.Equal(4, resumen.NumeroDesembolsos);
        Assert.Equal(6, resumen.NumeroMovimientos);
        Assert.Equal(2, resumen.NumeroBecarios);
        Assert.Equal("USD=600.00;VES=50.00", resumen.NetoPorMonedaTexto());
    }

    [Fact]
    public void Debe_Aceptar_Cuando_LasSumasDeLosArchivosCoinciden()
    {
        var resumen = ConsolidadorPaqueteAuditoria.Resumir(Datos(), _corte);

        ConsolidadorPaqueteAuditoria.ExigirSumasCuadradas(resumen, Sumas(600m, 4, nominaUsd: 600m));
    }

    [Theory]
    [InlineData(600.01, 4)]
    [InlineData(600, 3)]
    public void Debe_Rechazar_Cuando_ElDetalleNoCuadraConElResumen(decimal netoUsd, int filas)
    {
        var resumen = ConsolidadorPaqueteAuditoria.Resumir(Datos(), _corte);

        var excepcion = Assert.Throws<SumatoriaDesembolsosNoCuadraException>(
            () => ConsolidadorPaqueteAuditoria.ExigirSumasCuadradas(resumen, Sumas(netoUsd, filas, nominaUsd: null)));

        Assert.Equal("SUMATORIA_DESEMBOLSOS_NO_CUADRA", excepcion.Codigo);
    }

    [Fact]
    public void Debe_Rechazar_Cuando_LaNominaNoSumaLoDesembolsadoPorBeca()
    {
        var resumen = ConsolidadorPaqueteAuditoria.Resumir(Datos(), _corte);

        Assert.Throws<SumatoriaDesembolsosNoCuadraException>(
            () => ConsolidadorPaqueteAuditoria.ExigirSumasCuadradas(resumen, Sumas(600m, 4, nominaUsd: 500m)));
    }

    [Fact]
    public void Debe_RegistrarLaConstanciaConVerificaciones_Cuando_HuboSegundoFactor()
    {
        var plantilla = Plantilla();

        var exportacion = ExportacionAuditoriaExterna.Registrar(
            Guid.NewGuid(), plantilla, Guid.NewGuid(), true, true, "USD=600.00", 6, 2, _corte, new string('a', 64), 100, _corte);

        Assert.True(exportacion.Verificado2FAEnSolicitud);
        Assert.True(exportacion.SumatoriaDesembolsosVerificada);
        Assert.Equal(plantilla.Id, exportacion.PlantillaId);
        Assert.Equal(plantilla.PeriodosAcademicosIds, exportacion.PeriodosAcademicosIds);
        Assert.Equal(FormatoExportacion.Pdf, exportacion.FormatoResumen);
    }

    [Fact]
    public void Debe_Rechazar_Cuando_NoHuboSegundoFactorOLaPlantillaEstaInactiva()
    {
        var plantilla = Plantilla();

        Assert.Throws<SegundoFactorNoVerificadoException>(() => ExportacionAuditoriaExterna.Registrar(
            Guid.NewGuid(), plantilla, Guid.NewGuid(), false, true, string.Empty, 0, 0, _corte, new string('a', 64), 1, _corte));

        plantilla.Desactivar(Guid.NewGuid(), _corte);
        Assert.Throws<PlantillaExportacionInactivaException>(() => ExportacionAuditoriaExterna.Registrar(
            Guid.NewGuid(), plantilla, Guid.NewGuid(), true, true, string.Empty, 0, 0, _corte, new string('a', 64), 1, _corte));
    }

    [Fact]
    public void Debe_Rechazar_Cuando_LaHuellaNoEsSha256()
    {
        Assert.Throws<ArgumentException>(() => ExportacionAuditoriaExterna.Registrar(
            Guid.NewGuid(), Plantilla(), Guid.NewGuid(), true, true, string.Empty, 0, 0, _corte, "ABC", 1, _corte));
    }

    internal static DatosPaqueteAuditoria Datos()
    {
        var programa = Guid.NewGuid();
        var periodo = Guid.NewGuid();
        MovimientoFondo M(TipoHechoReporte tipo, decimal monto, string moneda = "USD", Guid? beca = null)
            => new(Guid.NewGuid(), "ms-prg", tipo, _corte.AddDays(-5), _corte.AddDays(-5), programa, periodo, null, null, beca, null, monto, moneda);

        return new DatosPaqueteAuditoria(
            [
                M(TipoHechoReporte.PresupuestoAsignado, 5000m),
                M(TipoHechoReporte.FondoDonanteAsignado, 3000m),
                M(TipoHechoReporte.DesembolsoConfirmado, 400m, beca: _beca1),
                M(TipoHechoReporte.DesembolsoRevertido, 100m, beca: _beca1),
                M(TipoHechoReporte.DesembolsoConfirmado, 300m, beca: _beca2),
                M(TipoHechoReporte.DesembolsoConfirmado, 50m, "VES", _beca2),
            ],
            [
                new BecaNomina(_beca1, Guid.NewGuid(), programa, periodo, null, null, _corte.AddDays(-30), false),
                new BecaNomina(_beca2, Guid.NewGuid(), programa, periodo, null, null, _corte.AddDays(-30), true),
            ]);
    }

    private static SumasArchivosPaquete Sumas(decimal netoUsd, int filas, decimal? nominaUsd)
        => new(
            new Dictionary<string, decimal> { ["USD"] = netoUsd, ["VES"] = 50m },
            filas,
            nominaUsd is null ? null : new Dictionary<string, decimal> { ["USD"] = nominaUsd.Value, ["VES"] = 50m });

    private static PlantillaExportacionAuditoria Plantilla()
        => PlantillaExportacionAuditoria.Crear(
            new ParametrosExportacion("Anual", [Guid.NewGuid()], [], [], [], true, true, true, FormatoExportacion.Pdf), Guid.NewGuid(), _corte);
}
