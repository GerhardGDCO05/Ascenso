using System.Globalization;
using Ascenso.Auditoria.Application.Reportes.Puertos;
using Ascenso.Auditoria.Domain.Reportes.Enums;
using Ascenso.Auditoria.Domain.Reportes.ObjetosValor;
using ClosedXML.Excel;
using PdfSharp;
using PdfSharp.Drawing;
using PdfSharp.Pdf;

namespace Ascenso.Auditoria.Infrastructure.Reporteria;

/// <summary>
/// Convierte el reporte de impacto (ya anonimizado) en PDF con PDFsharp o en Excel con
/// ClosedXML (HU-33B). Ambos formatos llevan el sello institucional, el código de
/// verificación y la fecha de corte de los datos.
/// </summary>
public sealed class GeneradorDocumentoImpacto : IGeneradorDocumentoImpacto
{
    public const string Fundacion = "Fundación Ascenso";
    public const string Titulo = "Reporte de impacto para donantes";
    public const string TextoSello = "SELLO INSTITUCIONAL";

    private static readonly CultureInfo _cultura = CultureInfo.GetCultureInfo("es-VE");

    public byte[] Generar(ReporteImpactoDonante reporte, SelloInstitucional sello, FormatoExportacion formato)
    {
        ArgumentNullException.ThrowIfNull(reporte);
        ArgumentNullException.ThrowIfNull(sello);

        return formato switch
        {
            FormatoExportacion.Pdf => GenerarPdf(reporte, sello),
            FormatoExportacion.Excel => GenerarExcel(reporte, sello),
            _ => throw new ArgumentOutOfRangeException(nameof(formato), "El formato no es válido."),
        };
    }

    /// <summary>Líneas de la cabecera comunes a ambos formatos.</summary>
    internal static IReadOnlyList<(string Etiqueta, string Valor)> Cabecera(ReporteImpactoDonante reporte, SelloInstitucional sello)
        =>
        [
            ("Donante", reporte.DonanteId.ToString()),
            ("Periodo académico", sello.PeriodoAcademicoId?.ToString() ?? "Todos"),
            ("Programa", sello.ProgramaBecaId?.ToString() ?? "Todos los que financia"),
            ("Fecha de corte de los datos", Fecha(reporte.FechaCorte)),
            ("Fecha de generación", Fecha(sello.FechaGeneracion)),
            ("Código de verificación", sello.CodigoVerificacion.ToString()),
        ];

    internal static IReadOnlyList<(string Indicador, string Valor)> Indicadores(ReporteImpactoDonante reporte)
        =>
        [
            ("Programas financiados", reporte.ProgramasFinanciados.Count.ToString(_cultura)),
            ("Becarios financiados", reporte.NumeroBecariosFinanciados.ToString(_cultura)),
            ("Becarios activos", reporte.BecariosActivos.ToString(_cultura)),
            ("Becas finalizadas", reporte.BecasFinalizadas.ToString(_cultura)),
            ("Promedio académico general (0 a 20)", reporte.PromedioAcademicoGeneral?.ToString("0.00", _cultura) ?? "No se muestra: menos de 3 becarios con notas"),
            ("Becarios con notas registradas", reporte.BecariosConPromedio.ToString(_cultura)),
        ];

    private static string Fecha(DateTimeOffset fecha)
        => fecha.ToUniversalTime().ToString("dd/MM/yyyy HH:mm 'UTC'", CultureInfo.InvariantCulture);

    private static string Monto(decimal monto) => monto.ToString("N2", _cultura);

    private static string Si(bool valor) => valor ? "Sí" : "No";

    private static byte[] GenerarPdf(ReporteImpactoDonante reporte, SelloInstitucional sello)
    {
        ResolutorFuenteReportes.AsegurarRegistrado();

        using var documento = new PdfDocument();
        documento.Info.Title = Titulo;
        documento.Info.Author = Fundacion;
        documento.Info.Subject = $"Impacto del donante {reporte.DonanteId}";
        documento.Info.Creator = "MS-AUD";
        documento.Info.CreationDate = sello.FechaGeneracion.UtcDateTime;

        var lienzo = new LienzoPdf(documento);
        lienzo.Titulo(Fundacion, 18);
        lienzo.Titulo(Titulo.ToUpperInvariant(), 13);
        lienzo.Espacio(6);
        foreach (var (etiqueta, valor) in Cabecera(reporte, sello))
        {
            lienzo.Linea($"{etiqueta}: {valor}");
        }

        lienzo.Seccion("Becarios y resultados académicos agregados");
        foreach (var (indicador, valor) in Indicadores(reporte))
        {
            lienzo.Linea($"{indicador}: {valor}");
        }

        lienzo.Seccion("Ejecución presupuestaria");
        if (reporte.Ejecucion.Count == 0)
        {
            lienzo.Linea("Sin aportes registrados en el periodo.");
        }

        foreach (var e in reporte.Ejecucion)
        {
            lienzo.Linea($"{e.Moneda}: aportado {Monto(e.TotalAportado)} · desembolsado {Monto(e.TotalDesembolsado)} · ejecución {e.PorcentajeEjecucion.ToString("0.00", _cultura)} %");
        }

        Distribucion(lienzo, "Perfil general por carrera", reporte.DistribucionPorCarrera);
        Distribucion(lienzo, "Perfil general por universidad aliada", reporte.DistribucionPorUniversidad);
        Distribucion(lienzo, "Perfil general por rango de ingreso familiar", reporte.DistribucionPorRangoIngreso);

        lienzo.Seccion("Casos individuales con consentimiento");
        if (reporte.CasosIndividuales.Count == 0)
        {
            lienzo.Linea("Ningún becario autorizó presentar su caso de forma individual a este donante.");
        }

        foreach (var c in reporte.CasosIndividuales)
        {
            lienzo.Linea($"Beca {c.BecaId} · carrera {c.CarreraId?.ToString() ?? "—"} · rango {c.RangoIngresoFamiliar ?? "—"} · promedio {c.UltimoPromedioAcademico?.ToString("0.00", _cultura) ?? "—"} · {(c.Activa ? "activa" : "finalizada")}");
        }

        lienzo.Espacio(8);
        lienzo.Nota("Datos agregados y anonimizados (RN-AUD-02): las categorías con menos de 3 becarios se agrupan en OTROS y nunca se incluye el ingreso familiar exacto.");
        lienzo.Sello(
        [
            $"{TextoSello} · {Fundacion}",
            $"Código de verificación: {sello.CodigoVerificacion}",
            $"Fecha de corte: {Fecha(reporte.FechaCorte)} · Generado: {Fecha(sello.FechaGeneracion)}",
        ]);
        lienzo.Cerrar();

        using var memoria = new MemoryStream();
        documento.Save(memoria, false);
        return memoria.ToArray();
    }

    private static void Distribucion(LienzoPdf lienzo, string titulo, IReadOnlyList<CeldaAgregada> celdas)
    {
        lienzo.Seccion(titulo);
        if (celdas.Count == 0)
        {
            lienzo.Linea("Sin becarios.");
        }

        foreach (var celda in celdas)
        {
            lienzo.Linea($"{celda.Categoria}: {celda.Becarios.ToString(_cultura)} becario(s)");
        }
    }

    private static byte[] GenerarExcel(ReporteImpactoDonante reporte, SelloInstitucional sello)
    {
        using var libro = new XLWorkbook();
        libro.Properties.Title = Titulo;
        libro.Properties.Author = Fundacion;
        libro.Properties.Company = Fundacion;
        libro.Properties.Subject = $"Impacto del donante {reporte.DonanteId}";

        var resumen = libro.Worksheets.Add("Resumen");
        var fila = 1;
        resumen.Cell(fila, 1).Value = Fundacion;
        resumen.Cell(fila++, 1).Style.Font.SetBold().Font.SetFontSize(16);
        resumen.Cell(fila, 1).Value = Titulo;
        resumen.Cell(fila++, 1).Style.Font.SetBold().Font.SetFontSize(13);
        resumen.Cell(fila, 1).Value = $"{TextoSello} · Código de verificación {sello.CodigoVerificacion}";
        resumen.Range(fila, 1, fila, 4).Style.Fill.SetBackgroundColor(XLColor.FromHtml("#1F4E79")).Font.SetFontColor(XLColor.White).Font.SetBold();
        fila += 2;

        foreach (var (etiqueta, valor) in Cabecera(reporte, sello))
        {
            fila = Par(resumen, fila, etiqueta, valor);
        }

        fila = Encabezado(resumen, fila + 1, "Indicador", "Valor");
        foreach (var (indicador, valor) in Indicadores(reporte))
        {
            fila = Par(resumen, fila, indicador, valor);
        }

        fila = Encabezado(resumen, fila + 1, "Moneda", "Aportado", "Desembolsado", "Ejecución %");
        foreach (var e in reporte.Ejecucion)
        {
            resumen.Cell(fila, 1).Value = e.Moneda;
            resumen.Cell(fila, 2).Value = e.TotalAportado;
            resumen.Cell(fila, 3).Value = e.TotalDesembolsado;
            resumen.Cell(fila, 4).Value = e.PorcentajeEjecucion;
            resumen.Range(fila, 2, fila, 4).Style.NumberFormat.Format = "#,##0.00";
            fila++;
        }

        resumen.Cell(fila + 1, 1).Value = "Datos agregados y anonimizados (RN-AUD-02): las categorías con menos de 3 becarios se agrupan en OTROS y nunca se incluye el ingreso familiar exacto.";
        resumen.Column(1).Width = 42;
        resumen.Columns(2, 4).Width = 40;

        var perfil = libro.Worksheets.Add("Perfil general");
        var filaPerfil = 1;
        filaPerfil = TablaDistribucion(perfil, filaPerfil, "Carrera", reporte.DistribucionPorCarrera);
        filaPerfil = TablaDistribucion(perfil, filaPerfil + 1, "Universidad aliada", reporte.DistribucionPorUniversidad);
        TablaDistribucion(perfil, filaPerfil + 1, "Rango de ingreso familiar", reporte.DistribucionPorRangoIngreso);
        perfil.Column(1).Width = 40;
        perfil.Column(2).Width = 12;

        var casos = libro.Worksheets.Add("Casos con consentimiento");
        var filaCasos = Encabezado(casos, 1, "Beca", "Programa", "Universidad", "Carrera", "Rango de ingreso", "Último promedio", "Estado");
        foreach (var c in reporte.CasosIndividuales)
        {
            casos.Cell(filaCasos, 1).Value = c.BecaId.ToString();
            casos.Cell(filaCasos, 2).Value = c.ProgramaBecaId.ToString();
            casos.Cell(filaCasos, 3).Value = c.UniversidadAliadaId?.ToString() ?? "—";
            casos.Cell(filaCasos, 4).Value = c.CarreraId?.ToString() ?? "—";
            casos.Cell(filaCasos, 5).Value = c.RangoIngresoFamiliar ?? "—";
            casos.Cell(filaCasos, 6).Value = c.UltimoPromedioAcademico is { } promedio ? promedio : "—";
            casos.Cell(filaCasos, 7).Value = c.Activa ? "ACTIVA" : "FINALIZADA";
            filaCasos++;
        }

        if (reporte.CasosIndividuales.Count == 0)
        {
            casos.Cell(filaCasos, 1).Value = "Ningún becario autorizó presentar su caso de forma individual a este donante.";
        }

        casos.Columns(1, 7).Width = 38;

        // El archivo se entrega de solo lectura: cualquier cambio rompe la huella registrada.
        foreach (var hoja in libro.Worksheets)
        {
            hoja.Protect();
        }

        using var memoria = new MemoryStream();
        libro.SaveAs(memoria);
        return memoria.ToArray();
    }

    private static int Par(IXLWorksheet hoja, int fila, string etiqueta, string valor)
    {
        hoja.Cell(fila, 1).Value = etiqueta;
        hoja.Cell(fila, 1).Style.Font.SetBold();
        hoja.Cell(fila, 2).Value = valor;
        return fila + 1;
    }

    private static int Encabezado(IXLWorksheet hoja, int fila, params string[] titulos)
    {
        for (var i = 0; i < titulos.Length; i++)
        {
            hoja.Cell(fila, i + 1).Value = titulos[i];
        }

        hoja.Range(fila, 1, fila, titulos.Length).Style.Font.SetBold().Fill.SetBackgroundColor(XLColor.FromHtml("#D9E2F3"));
        return fila + 1;
    }

    private static int TablaDistribucion(IXLWorksheet hoja, int fila, string dimension, IReadOnlyList<CeldaAgregada> celdas)
    {
        fila = Encabezado(hoja, fila, dimension, "Becarios");
        foreach (var celda in celdas)
        {
            hoja.Cell(fila, 1).Value = celda.Categoria;
            hoja.Cell(fila, 2).Value = celda.Becarios;
            fila++;
        }

        return fila;
    }

    /// <summary>
    /// Escribe texto en páginas A4 y agrega páginas nuevas cuando se llena la actual.
    /// </summary>
    private sealed class LienzoPdf
    {
        private const double Margen = 50;
        private const double AnchoContenido = 595 - (Margen * 2);
        private const double LimiteInferior = 842 - 70;

        private readonly PdfDocument _documento;
        private readonly XFont _cuerpo = new(ResolutorFuenteReportes.Familia, 10, XFontStyleEx.Regular);
        private readonly XFont _seccion = new(ResolutorFuenteReportes.Familia, 12, XFontStyleEx.Bold);
        private readonly XFont _nota = new(ResolutorFuenteReportes.Familia, 8, XFontStyleEx.Regular);
        private PdfPage _pagina = null!;
        private XGraphics _grafico = null!;
        private double _y;

        public LienzoPdf(PdfDocument documento)
        {
            _documento = documento;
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
                    $"{Fundacion} · {GeneradorDocumentoImpacto.Titulo} · Página {i + 1} de {total}",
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
}
