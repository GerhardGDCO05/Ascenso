namespace Ascenso.Auditoria.Domain.Reportes.Enums;

/// <summary>
/// Formatos en que se exporta un reporte de impacto (HU-33B).
/// </summary>
public enum FormatoExportacion
{
    Pdf = 1,
    Excel = 2,
}

/// <summary>
/// Códigos, extensiones y tipos MIME de cada formato.
/// </summary>
public static class CodigoFormatoExportacion
{
    public static string ACodigo(this FormatoExportacion formato) => formato switch
    {
        FormatoExportacion.Pdf => "PDF",
        FormatoExportacion.Excel => "XLSX",
        _ => throw new ArgumentOutOfRangeException(nameof(formato), "El formato no es válido."),
    };

    public static string Extension(this FormatoExportacion formato) => formato switch
    {
        FormatoExportacion.Pdf => "pdf",
        FormatoExportacion.Excel => "xlsx",
        _ => throw new ArgumentOutOfRangeException(nameof(formato), "El formato no es válido."),
    };

    public static string TipoMime(this FormatoExportacion formato) => formato switch
    {
        FormatoExportacion.Pdf => "application/pdf",
        FormatoExportacion.Excel => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        _ => throw new ArgumentOutOfRangeException(nameof(formato), "El formato no es válido."),
    };

    public static bool TryDesdeCodigo(string? codigo, out FormatoExportacion formato)
    {
        switch (codigo?.Trim().ToUpperInvariant())
        {
            case "PDF":
                formato = FormatoExportacion.Pdf;
                return true;
            case "XLSX":
            case "EXCEL":
                formato = FormatoExportacion.Excel;
                return true;
            default:
                formato = default;
                return false;
        }
    }

    public static FormatoExportacion DesdeCodigo(string codigo)
        => TryDesdeCodigo(codigo, out var formato)
            ? formato
            : throw new ArgumentOutOfRangeException(nameof(codigo), $"'{codigo}' no es un formato válido.");
}
