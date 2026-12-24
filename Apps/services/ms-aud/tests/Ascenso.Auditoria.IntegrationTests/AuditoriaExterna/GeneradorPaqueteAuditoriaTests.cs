using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Ascenso.Auditoria.Application.AuditoriaExterna.Puertos;
using Ascenso.Auditoria.Domain.AuditoriaExterna.Agregados;
using Ascenso.Auditoria.Domain.AuditoriaExterna.ObjetosValor;
using Ascenso.Auditoria.Domain.AuditoriaExterna.Servicios;
using Ascenso.Auditoria.Domain.Reportes.Enums;
using Ascenso.Auditoria.Infrastructure.Adapters.Reporteria;
using ClosedXML.Excel;
using PdfSharp.Pdf.IO;

namespace Ascenso.Auditoria.IntegrationTests.AuditoriaExterna;

/// <summary>
/// Genera paquetes reales y comprueba su contenido, las sumas releídas de los CSV y las
/// huellas del manifiesto (HU-36B).
/// </summary>
public sealed class GeneradorPaqueteAuditoriaTests
{
    private static readonly DateTimeOffset _ahora = new(2026, 12, 21, 15, 0, 0, TimeSpan.Zero);
    private static readonly Guid _beca1 = Guid.NewGuid();
    private static readonly Guid _beca2 = Guid.NewGuid();
    private static readonly Guid _becaSinActivacion = Guid.NewGuid();

    private readonly GeneradorPaqueteAuditoria _generador = new();

    [Fact]
    public void Debe_IncluirTodosLosArchivosYCuadrarLasSumas_Cuando_LaPlantillaPideTodo()
    {
        var (zip, sumas, resumen) = Generar(FormatoExportacion.Excel, resumenFondos: true, nominas: true, respaldos: true);

        using var archivo = new ZipArchive(new MemoryStream(zip));
        Assert.Equal(
            ["desembolsos.csv", "manifiesto.json", "nomina_becarios.csv", "respaldos_contables.csv", "resumen.xlsx"],
            archivo.Entries.Select(e => e.FullName).Order(StringComparer.Ordinal));
        Assert.Equal(612.50m, sumas.NetoDesembolsosPorMoneda["USD"]);
        Assert.Equal(4, sumas.FilasDesembolsos);
        Assert.Equal(612.50m, sumas.NetoNominaPorMoneda!["USD"]);
        ConsolidadorPaqueteAuditoria.ExigirSumasCuadradas(resumen, sumas);

        var nomina = Texto(archivo, "nomina_becarios.csv");
        Assert.Contains("FINALIZADA", nomina, StringComparison.Ordinal);
        Assert.Contains("SIN_ACTIVACION_EN_ALCANCE", nomina, StringComparison.Ordinal);
        Assert.Contains("-100.00", Texto(archivo, "desembolsos.csv"), StringComparison.Ordinal);
        Assert.Contains("FONDO_DONANTE_ASIGNADO", Texto(archivo, "respaldos_contables.csv"), StringComparison.Ordinal);

        using var libro = new XLWorkbook(Abrir(archivo, "resumen.xlsx"));
        var hoja = libro.Worksheet("Resumen");
        Assert.True(hoja.IsProtected);
        Assert.Contains(hoja.CellsUsed(), c => c.GetString().StartsWith("SELLO INSTITUCIONAL", StringComparison.Ordinal));
        Assert.Contains(hoja.CellsUsed(), c => c.GetString() == "Neto desembolsado");
    }

    [Fact]
    public void Debe_DeclararEnElManifiestoLaHuellaDeCadaArchivo_Cuando_SeGenera()
    {
        var (zip, _, _) = Generar(FormatoExportacion.Pdf, resumenFondos: true, nominas: false, respaldos: false);

        using var archivo = new ZipArchive(new MemoryStream(zip));
        using var manifiesto = JsonDocument.Parse(Texto(archivo, "manifiesto.json"));
        var declarados = manifiesto.RootElement.GetProperty("archivos").EnumerateArray().ToList();

        Assert.Equal(["resumen.pdf", "desembolsos.csv"], declarados.Select(a => a.GetProperty("nombre").GetString()));
        foreach (var declarado in declarados)
        {
            var bytes = Bytes(archivo, declarado.GetProperty("nombre").GetString()!);
            Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(bytes)), declarado.GetProperty("sha256").GetString());
        }

        Assert.Equal(612.50m, manifiesto.RootElement.GetProperty("totales")[0].GetProperty("netoDesembolsado").GetDecimal());
        using var pdf = PdfReader.Open(new MemoryStream(Bytes(archivo, "resumen.pdf")), PdfDocumentOpenMode.Import);
        Assert.True(pdf.PageCount >= 1);
    }

    [Fact]
    public void Debe_SumarElDetalleAunqueNoSeIncluya_Cuando_LaPlantillaSoloPideNomina()
    {
        var (zip, sumas, _) = Generar(FormatoExportacion.Pdf, resumenFondos: false, nominas: true, respaldos: false);

        using var archivo = new ZipArchive(new MemoryStream(zip));
        Assert.DoesNotContain(archivo.Entries, e => e.FullName == "desembolsos.csv");
        Assert.Equal(4, sumas.FilasDesembolsos);
        Assert.Equal(612.50m, sumas.NetoDesembolsosPorMoneda["USD"]);
    }

    [Fact]
    public void Debe_GenerarElMismoZip_Cuando_SeRepiteConLosMismosDatos()
    {
        var plantilla = Plantilla(FormatoExportacion.Excel, true, true, true);
        var datos = Datos();
        var resumen = ConsolidadorPaqueteAuditoria.Resumir(datos, _ahora);
        var sello = new SelloPaquete(Guid.NewGuid(), _ahora);

        var csv1 = Texto(new ZipArchive(new MemoryStream(_generador.Generar(plantilla, datos, resumen, sello).Zip)), "desembolsos.csv");
        var csv2 = Texto(new ZipArchive(new MemoryStream(_generador.Generar(plantilla, datos, resumen, sello).Zip)), "desembolsos.csv");

        Assert.Equal(csv1, csv2);
    }

    private (byte[] Zip, SumasArchivosPaquete Sumas, ResumenPaqueteAuditoria Resumen) Generar(FormatoExportacion formato, bool resumenFondos, bool nominas, bool respaldos)
    {
        var datos = Datos();
        var resumen = ConsolidadorPaqueteAuditoria.Resumir(datos, _ahora);
        var paquete = _generador.Generar(Plantilla(formato, resumenFondos, nominas, respaldos), datos, resumen, new SelloPaquete(Guid.NewGuid(), _ahora));
        return (paquete.Zip, paquete.Sumas, resumen);
    }

    private static PlantillaExportacionAuditoria Plantilla(FormatoExportacion formato, bool resumenFondos, bool nominas, bool respaldos)
        => PlantillaExportacionAuditoria.Crear(
            new ParametrosExportacion("SUDEBAN 2026", [Guid.NewGuid()], [], [], [], resumenFondos, nominas, respaldos, formato), Guid.NewGuid(), _ahora);

    private static DatosPaqueteAuditoria Datos()
    {
        var programa = Guid.NewGuid();
        var periodo = Guid.NewGuid();
        MovimientoFondo M(TipoHechoReporte tipo, decimal monto, Guid? beca = null, Guid? donante = null)
            => new(Guid.NewGuid(), "ms-prg", tipo, _ahora.AddDays(-3), _ahora.AddDays(-3), programa, periodo, null, null, beca, donante, monto, "USD");

        return new DatosPaqueteAuditoria(
            [
                M(TipoHechoReporte.PresupuestoAsignado, 10000m),
                M(TipoHechoReporte.FondoDonanteAsignado, 4000m, donante: Guid.NewGuid()),
                M(TipoHechoReporte.DesembolsoConfirmado, 400m, _beca1),
                M(TipoHechoReporte.DesembolsoRevertido, 100m, _beca1),
                M(TipoHechoReporte.DesembolsoConfirmado, 250.25m, _beca2),
                M(TipoHechoReporte.DesembolsoConfirmado, 62.25m, _becaSinActivacion),
            ],
            [
                new BecaNomina(_beca1, Guid.NewGuid(), programa, periodo, null, null, _ahora.AddDays(-40), false),
                new BecaNomina(_beca2, Guid.NewGuid(), programa, periodo, null, null, _ahora.AddDays(-40), true),
                new BecaNomina(Guid.NewGuid(), Guid.NewGuid(), programa, periodo, null, null, _ahora.AddDays(-10), false),
            ]);
    }

    private static byte[] Bytes(ZipArchive archivo, string nombre)
    {
        using var flujo = archivo.GetEntry(nombre)!.Open();
        using var memoria = new MemoryStream();
        flujo.CopyTo(memoria);
        return memoria.ToArray();
    }

    private static MemoryStream Abrir(ZipArchive archivo, string nombre) => new(Bytes(archivo, nombre));

    private static string Texto(ZipArchive archivo, string nombre) => Encoding.UTF8.GetString(Bytes(archivo, nombre));
}
