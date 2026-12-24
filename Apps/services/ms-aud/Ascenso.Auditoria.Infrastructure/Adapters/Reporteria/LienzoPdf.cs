using PdfSharp;
using PdfSharp.Drawing;
using PdfSharp.Pdf;

namespace Ascenso.Auditoria.Infrastructure.Adapters.Reporteria;

/// <summary>
/// Escribe texto en páginas A4 y agrega páginas nuevas cuando se llena la actual.
/// </summary>
internal sealed class LienzoPdf
{
    private const double Margen = 50;
    private const double AnchoContenido = 595 - (Margen * 2);
    private const double LimiteInferior = 842 - 70;

    private readonly PdfDocument _documento;
    private readonly XFont _cuerpo;
    private readonly XFont _seccion;
    private readonly XFont _nota;
    private readonly string _pie;
    private PdfPage _pagina = null!;
    private XGraphics _grafico = null!;
    private double _y;

    public LienzoPdf(PdfDocument documento, string pie)
    {
        // La fuente embebida se registra antes de crear cualquier XFont, sea cual sea el
        // generador que use el lienzo primero.
        ResolutorFuenteReportes.AsegurarRegistrado();
        _cuerpo = new XFont(ResolutorFuenteReportes.Familia, 10, XFontStyleEx.Regular);
        _seccion = new XFont(ResolutorFuenteReportes.Familia, 12, XFontStyleEx.Bold);
        _nota = new XFont(ResolutorFuenteReportes.Familia, 8, XFontStyleEx.Regular);
        _documento = documento;
        _pie = pie;
        NuevaPagina();
    }

    public void Titulo(string texto, double tamano)
    {
        var fuente = new XFont(ResolutorFuenteReportes.Familia, tamano, XFontStyleEx.Bold);
        Escribir(texto, fuente, tamano + 8);
    }

    public void Seccion(string texto)
    {
        Espacio(8);
        Escribir(texto, _seccion, 18);
    }

    public void Linea(string texto)
    {
        foreach (var parte in Partir(texto, _cuerpo))
        {
            Escribir(parte, _cuerpo, 14);
        }
    }

    public void Nota(string texto)
    {
        foreach (var parte in Partir(texto, _nota))
        {
            Escribir(parte, _nota, 11);
        }
    }

    public void Espacio(double alto) => _y += alto;

    public void Sello(IReadOnlyList<string> lineas)
    {
        var alto = 16 + (lineas.Count * 14);
        if (_y + alto > LimiteInferior)
        {
            NuevaPagina();
        }

        _y += 10;
        var marco = new XRect(Margen, _y, AnchoContenido, alto);
        _grafico.DrawRoundedRectangle(new XPen(XColor.FromArgb(31, 78, 121), 1.5), XBrushes.White, marco, new XSize(10, 10));
        var y = _y + 8;
        foreach (var linea in lineas)
        {
            _grafico.DrawString(linea, _cuerpo, XBrushes.Black, new XRect(Margen + 10, y, AnchoContenido - 20, 14), XStringFormats.TopLeft);
            y += 14;
        }

        _y += alto;
    }

    public void Cerrar()
    {
        _grafico.Dispose();
        var total = _documento.PageCount;
        for (var i = 0; i < total; i++)
        {
            using var grafico = XGraphics.FromPdfPage(_documento.Pages[i], XGraphicsPdfPageOptions.Append);
            grafico.DrawString(
                $"{_pie} · Página {i + 1} de {total}",
                _nota,
                XBrushes.Gray,
                new XRect(Margen, 842 - 40, AnchoContenido, 12),
                XStringFormats.TopCenter);
        }
    }

    private void Escribir(string texto, XFont fuente, double alto)
    {
        if (_y + alto > LimiteInferior)
        {
            NuevaPagina();
        }

        _grafico.DrawString(texto, fuente, XBrushes.Black, new XRect(Margen, _y, AnchoContenido, alto), XStringFormats.TopLeft);
        _y += alto;
    }

    private IEnumerable<string> Partir(string texto, XFont fuente)
    {
        var linea = string.Empty;
        foreach (var palabra in texto.Split(' '))
        {
            var candidata = linea.Length == 0 ? palabra : $"{linea} {palabra}";
            if (linea.Length > 0 && _grafico.MeasureString(candidata, fuente).Width > AnchoContenido)
            {
                yield return linea;
                linea = palabra;
            }
            else
            {
                linea = candidata;
            }
        }

        if (linea.Length > 0)
        {
            yield return linea;
        }
    }

    private void NuevaPagina()
    {
        _grafico?.Dispose();
        _pagina = _documento.AddPage();
        _pagina.Size = PageSize.A4;
        _grafico = XGraphics.FromPdfPage(_pagina);
        _y = Margen;
    }
}
