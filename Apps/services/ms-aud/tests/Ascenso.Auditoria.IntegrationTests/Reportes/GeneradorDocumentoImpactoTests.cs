using System.Text;
using System.Text.RegularExpressions;
using Ascenso.Auditoria.Application.Reportes.Puertos;
using Ascenso.Auditoria.Domain.Comun;
using Ascenso.Auditoria.Domain.Reportes.Enums;
using Ascenso.Auditoria.Domain.Reportes.ObjetosValor;
using Ascenso.Auditoria.Domain.Reportes.Servicios;
using Ascenso.Auditoria.Infrastructure.Adapters.Reporteria;
using ClosedXML.Excel;
using PdfSharp.Pdf.IO;

namespace Ascenso.Auditoria.IntegrationTests.Reportes;

/// <summary>
/// Genera PDF y Excel reales del reporte de impacto y verifica su contenido (HU-33B).
/// </summary>
public sealed partial class GeneradorDocumentoImpactoTests
{
    private static readonly DateTimeOffset _corte = new(2026, 12, 21, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid _donante = Guid.NewGuid();
    private static readonly Guid _carrera = Guid.NewGuid();

    private readonly GeneradorDocumentoImpacto _generador = new();
    private readonly SelloInstitucional _sello = new(Guid.NewGuid(), _corte.AddMinutes(1), Guid.NewGuid(), null);

    [Fact]
    public void Debe_GenerarUnPdfValido_Cuando_SePideEnPdf()
    {
        var pdf = _generador.Generar(Reporte(3), _sello, FormatoExportacion.Pdf);

        Assert.Equal("%PDF", Encoding.ASCII.GetString(pdf, 0, 4));
        using var documento = PdfReader.Open(new MemoryStream(pdf), PdfDocumentOpenMode.Import);
        Assert.Equal(GeneradorDocumentoImpacto.Titulo, documento.Info.Title);
        Assert.Equal(GeneradorDocumentoImpacto.Fundacion, documento.Info.Author);
    }

    [Fact]
    public void Debe_AgregarPaginas_Cuando_HayMuchosCasosConConsentimiento()
    {
        var pdf = _generador.Generar(Reporte(150, consentidos: 150), _sello, FormatoExportacion.Pdf);

        using var documento = PdfReader.Open(new MemoryStream(pdf), PdfDocumentOpenMode.Import);
        Assert.True(documento.PageCount > 1);
    }

    [Fact]
    public void Debe_IncluirSelloFechaDeCorteYPerfilAnonimizado_Cuando_SePideEnExcel()
    {
        var reporte = Reporte(4, consentidos: 1);

        var xlsx = _generador.Generar(reporte, _sello, FormatoExportacion.Excel);

        using var libro = new XLWorkbook(new MemoryStream(xlsx));
        var resumen = libro.Worksheet("Resumen");
        var textos = resumen.CellsUsed().Select(c => c.GetString()).ToList();
        Assert.Contains(textos, t => t.Contains(GeneradorDocumentoImpacto.TextoSello, StringComparison.Ordinal) && t.Contains(ReferenciaPublica.CodigoVerificacion(_sello.CodigoVerificacion), StringComparison.Ordinal));
        Assert.Contains("21/12/2026 12:00 UTC", textos);
        Assert.Contains(textos, t => t == "USD");
        var perfil = libro.Worksheet("Perfil general").CellsUsed().Select(c => c.GetString()).ToList();
        Assert.Contains(ReferenciaPublica.Carrera(_carrera), perfil);
        var todos = libro.Worksheets.SelectMany(h => h.CellsUsed()).Select(c => c.GetString()).ToList();
        Assert.DoesNotContain(todos, t => PatronUuid().IsMatch(t));
        Assert.Contains(GeneradorReporteImpacto.CategoriaOtros, perfil);
        Assert.Equal(2, libro.Worksheet("Casos con consentimiento").RowsUsed().Count());
        Assert.All(libro.Worksheets, hoja => Assert.True(hoja.IsProtected));
    }

    private static ReporteImpactoDonante Reporte(int becarios, int consentidos = 0)
    {
        var becas = Enumerable.Range(0, becarios)
            .Select(i => new BecaFinanciada(Guid.NewGuid(), Guid.NewGuid(), null, i == 0 ? Guid.NewGuid() : _carrera, "RANGO_1", 15m + (i % 5), i % 4 != 0))
            .ToList();
        var datos = new DatosImpactoDonante(_donante, [Guid.NewGuid()], [new MontoPorMoneda("USD", 10_000m)], [new MontoPorMoneda("USD", 2_500m)], becas);
        return GeneradorReporteImpacto.Generar(datos, becas.Take(consentidos).Select(b => b.BecaId).ToHashSet(), _corte);
    }

    [GeneratedRegex("[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}", RegexOptions.IgnoreCase)]
    private static partial Regex PatronUuid();
}
