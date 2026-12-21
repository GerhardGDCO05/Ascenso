using Ascenso.Auditoria.Domain.Reportes.Agregados;
using Ascenso.Auditoria.Domain.Reportes.Enums;

namespace Ascenso.Auditoria.Domain.Tests.Reportes;

public sealed class ExportacionReporteImpactoTests
{
    private static readonly DateTimeOffset _fecha = new(2026, 12, 21, 15, 0, 0, TimeSpan.Zero);
    private static readonly string _hash = new('a', 64);

    [Theory]
    [InlineData("pdf", FormatoExportacion.Pdf)]
    [InlineData("XLSX", FormatoExportacion.Excel)]
    [InlineData("excel", FormatoExportacion.Excel)]
    public void Debe_ReconocerElFormato_Cuando_SeIndicaSuCodigo(string codigo, FormatoExportacion esperado)
    {
        Assert.True(CodigoFormatoExportacion.TryDesdeCodigo(codigo, out var formato));
        Assert.Equal(esperado, formato);
    }

    [Fact]
    public void Debe_RechazarElFormato_Cuando_NoEsPdfNiExcel()
    {
        Assert.False(CodigoFormatoExportacion.TryDesdeCodigo("docx", out _));
    }

    [Fact]
    public void Debe_DescribirElArchivo_Cuando_SeConsultaElFormato()
    {
        Assert.Equal("application/pdf", FormatoExportacion.Pdf.TipoMime());
        Assert.Equal("xlsx", FormatoExportacion.Excel.Extension());
    }

    [Fact]
    public void Debe_LlevarSelloYCodigo_Cuando_SeRegistraUnaExportacion()
    {
        var id = Guid.NewGuid();

        var exportacion = Registrar(id, _hash);

        Assert.Equal(id, exportacion.Id);
        Assert.Equal(id, exportacion.CorrelacionId);
        Assert.True(exportacion.SelloInstitucionalIncluido);
        Assert.Equal(_fecha.AddMinutes(-5), exportacion.FechaCorteDatos);
    }

    [Theory]
    [InlineData("")]
    [InlineData("ABCDEF")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    public void Debe_Rechazar_Cuando_LaHuellaNoEsUnSha256(string hash)
    {
        Assert.Throws<ArgumentException>(() => Registrar(Guid.NewGuid(), hash));
    }

    private static ExportacionReporteImpacto Registrar(Guid id, string hash)
        => ExportacionReporteImpacto.Registrar(
            id, Guid.NewGuid(), Guid.NewGuid(), null, null, FormatoExportacion.Pdf, _fecha.AddMinutes(-5), hash, 1024, 3, false, _fecha);
}
