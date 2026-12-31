using System.Globalization;
using Ascenso.Auditoria.Application.Reportes.Puertos;
using Ascenso.Auditoria.Domain.Comun;
using Ascenso.Auditoria.Domain.Reportes.Enums;
using Ascenso.Auditoria.Domain.Reportes.ObjetosValor;
using ClosedXML.Excel;
using PdfSharp.Pdf;

namespace Ascenso.Auditoria.Infrastructure.Adapters.Reporteria;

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
            ("Donante", ReferenciaPublica.Donante(reporte.DonanteId)),
            ("Periodo académico", sello.PeriodoAcademicoId is { } periodo ? ReferenciaPublica.Periodo(periodo) : "Todos"),
            ("Programa", sello.ProgramaBecaId is { } programa ? ReferenciaPublica.Programa(programa) : "Todos los que financia"),
            ("Fecha de corte de los datos", Fecha(reporte.FechaCorte)),
            ("Fecha de generación", Fecha(sello.FechaGeneracion)),
            ("Código de verificación", ReferenciaPublica.CodigoVerificacion(sello.CodigoVerificacion)),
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
        documento.Info.Subject = $"Impacto del donante {ReferenciaPublica.Donante(reporte.DonanteId)}";
        documento.Info.Creator = "MS-AUD";
        documento.Info.CreationDate = sello.FechaGeneracion.UtcDateTime;

        var lienzo = new LienzoPdf(documento, $"{Fundacion} · {Titulo}");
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

        Distribucion(lienzo, "Perfil general por carrera", reporte.DistribucionPorCarrera, ReferenciaPublica.Carrera);
        Distribucion(lienzo, "Perfil general por universidad aliada", reporte.DistribucionPorUniversidad, ReferenciaPublica.Universidad);
        Distribucion(lienzo, "Perfil general por rango de ingreso familiar", reporte.DistribucionPorRangoIngreso, null);

        lienzo.Seccion("Casos individuales con consentimiento");
        if (reporte.CasosIndividuales.Count == 0)
        {
            lienzo.Linea("Ningún becario autorizó presentar su caso de forma individual a este donante.");
        }

        foreach (var c in reporte.CasosIndividuales)
        {
            lienzo.Linea($"Beca {ReferenciaPublica.Beca(c.BecaId)} · carrera {(c.CarreraId is { } carrera ? ReferenciaPublica.Carrera(carrera) : "—")} · rango {c.RangoIngresoFamiliar ?? "—"} · promedio {c.UltimoPromedioAcademico?.ToString("0.00", _cultura) ?? "—"} · {(c.Activa ? "activa" : "finalizada")}");
        }

        lienzo.Espacio(8);
        lienzo.Nota("Datos agregados y anonimizados (RN-AUD-02): las categorías con menos de 3 becarios se agrupan en OTROS y nunca se incluye el ingreso familiar exacto.");
        lienzo.Sello(
        [
            $"{TextoSello} · {Fundacion}",
            $"Código de verificación: {ReferenciaPublica.CodigoVerificacion(sello.CodigoVerificacion)}",
            $"Fecha de corte: {Fecha(reporte.FechaCorte)} · Generado: {Fecha(sello.FechaGeneracion)}",
        ]);
        lienzo.Cerrar();

        using var memoria = new MemoryStream();
        documento.Save(memoria, false);
        return memoria.ToArray();
    }

    private static void Distribucion(LienzoPdf lienzo, string titulo, IReadOnlyList<CeldaAgregada> celdas, Func<Guid, string>? folio)
    {
        lienzo.Seccion(titulo);
        if (celdas.Count == 0)
        {
            lienzo.Linea("Sin becarios.");
        }

        foreach (var celda in celdas)
        {
            lienzo.Linea($"{Categoria(celda.Categoria, folio)}: {celda.Becarios.ToString(_cultura)} becario(s)");
        }
    }

    private static byte[] GenerarExcel(ReporteImpactoDonante reporte, SelloInstitucional sello)
    {
        using var libro = new XLWorkbook();
        libro.Properties.Title = Titulo;
        libro.Properties.Author = Fundacion;
        libro.Properties.Company = Fundacion;
        libro.Properties.Subject = $"Impacto del donante {ReferenciaPublica.Donante(reporte.DonanteId)}";

        var resumen = libro.Worksheets.Add("Resumen");
        var fila = 1;
        resumen.Cell(fila, 1).Value = Fundacion;
        resumen.Cell(fila++, 1).Style.Font.SetBold().Font.SetFontSize(16);
        resumen.Cell(fila, 1).Value = Titulo;
        resumen.Cell(fila++, 1).Style.Font.SetBold().Font.SetFontSize(13);
        resumen.Cell(fila, 1).Value = $"{TextoSello} · Código de verificación {ReferenciaPublica.CodigoVerificacion(sello.CodigoVerificacion)}";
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
        filaPerfil = TablaDistribucion(perfil, filaPerfil, "Carrera", reporte.DistribucionPorCarrera, ReferenciaPublica.Carrera);
        filaPerfil = TablaDistribucion(perfil, filaPerfil + 1, "Universidad aliada", reporte.DistribucionPorUniversidad, ReferenciaPublica.Universidad);
        TablaDistribucion(perfil, filaPerfil + 1, "Rango de ingreso familiar", reporte.DistribucionPorRangoIngreso, null);
        perfil.Column(1).Width = 40;
        perfil.Column(2).Width = 12;

        var casos = libro.Worksheets.Add("Casos con consentimiento");
        var filaCasos = Encabezado(casos, 1, "Beca", "Programa", "Universidad", "Carrera", "Rango de ingreso", "Último promedio", "Estado");
        foreach (var c in reporte.CasosIndividuales)
        {
            casos.Cell(filaCasos, 1).Value = ReferenciaPublica.Beca(c.BecaId);
            casos.Cell(filaCasos, 2).Value = ReferenciaPublica.Programa(c.ProgramaBecaId);
            casos.Cell(filaCasos, 3).Value = c.UniversidadAliadaId is { } universidad ? ReferenciaPublica.Universidad(universidad) : "—";
            casos.Cell(filaCasos, 4).Value = c.CarreraId is { } carreraCaso ? ReferenciaPublica.Carrera(carreraCaso) : "—";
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

    private static int TablaDistribucion(IXLWorksheet hoja, int fila, string dimension, IReadOnlyList<CeldaAgregada> celdas, Func<Guid, string>? folio)
    {
        fila = Encabezado(hoja, fila, dimension, "Becarios");
        foreach (var celda in celdas)
        {
            hoja.Cell(fila, 1).Value = Categoria(celda.Categoria, folio);
            hoja.Cell(fila, 2).Value = celda.Becarios;
            fila++;
        }

        return fila;
    }

    /// <summary>Las categorías por carrera o universidad llegan como UUID; las demás (OTROS, rangos) se muestran tal cual.</summary>
    internal static string Categoria(string categoria, Func<Guid, string>? folio)
        => folio is not null && Guid.TryParse(categoria, out var id) ? folio(id) : categoria;
}
