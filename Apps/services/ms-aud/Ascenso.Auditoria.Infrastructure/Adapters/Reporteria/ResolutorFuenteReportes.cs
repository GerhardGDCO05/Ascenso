using System.Reflection;
using PdfSharp.Fonts;

namespace Ascenso.Auditoria.Infrastructure.Adapters.Reporteria;

/// <summary>
/// Resolutor de fuentes autocontenido para PDFsharp: usa Liberation Sans embebida
/// (licencia SIL OFL) para que el PDF se genere igual en cualquier contenedor, sin
/// depender de las fuentes del sistema operativo. Mismo criterio que MS-BEC.
/// </summary>
internal sealed class ResolutorFuenteReportes : IFontResolver
{
    internal const string Familia = "ReportesAscenso";
    private const string NombreCara = "ReportesAscensoRegular";
    private const string RecursoFuente = "Ascenso.Auditoria.Infrastructure.Adapters.Reporteria.Recursos.LiberationSans-Regular.ttf";

    private static readonly Lazy<byte[]> _datosFuente = new(CargarFuente, LazyThreadSafetyMode.ExecutionAndPublication);
    private static readonly Lock _candado = new();

    public FontResolverInfo? ResolveTypeface(string familyName, bool bold, bool italic)
        => new(NombreCara, bold, italic);

    public byte[]? GetFont(string faceName) => _datosFuente.Value;

    public static void AsegurarRegistrado()
    {
        lock (_candado)
        {
            if (GlobalFontSettings.FontResolver is not ResolutorFuenteReportes)
            {
                GlobalFontSettings.FontResolver = new ResolutorFuenteReportes();
            }
        }
    }

    private static byte[] CargarFuente()
    {
        using var recurso = Assembly.GetExecutingAssembly().GetManifestResourceStream(RecursoFuente)
            ?? throw new InvalidOperationException($"No se encontró la fuente embebida '{RecursoFuente}'.");
        using var memoria = new MemoryStream();
        recurso.CopyTo(memoria);
        return memoria.ToArray();
    }
}
