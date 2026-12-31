using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Ascenso.Auditoria.Application.AuditoriaExterna.Puertos;
using Ascenso.Auditoria.Domain.AuditoriaExterna.Agregados;
using Ascenso.Auditoria.Domain.AuditoriaExterna.ObjetosValor;
using Ascenso.Auditoria.Domain.Comun;
using Ascenso.Auditoria.Domain.Reportes.Enums;
using ClosedXML.Excel;
using PdfSharp.Pdf;

namespace Ascenso.Auditoria.Infrastructure.Adapters.Reporteria;

/// <summary>
/// Arma el paquete de auditoría externa en un ZIP (HU-36B):
/// <list type="bullet">
/// <item><c>resumen.pdf</c> o <c>resumen.xlsx</c>: totales por moneda con sello institucional.</item>
/// <item><c>desembolsos.csv</c>: un desembolso por fila, con signo (resumen de fondos).</item>
/// <item><c>nomina_becarios.csv</c>: becas del alcance y neto desembolsado a cada una.</item>
/// <item><c>respaldos_contables.csv</c>: todos los hechos monetarios con su evento de origen.</item>
/// <item><c>manifiesto.json</c>: código, alcance, totales y SHA-256 de cada archivo.</item>
/// </list>
/// Después de escribir los CSV los vuelve a leer y devuelve sus sumas para que el
/// dominio compruebe que cuadran con el resumen.
/// </summary>
public sealed class GeneradorPaqueteAuditoria : IGeneradorPaqueteAuditoria
{
    public const string Titulo = "Paquete para auditoría externa";
    public const string ArchivoDesembolsos = "desembolsos.csv";
    public const string ArchivoNomina = "nomina_becarios.csv";
    public const string ArchivoRespaldos = "respaldos_contables.csv";
    public const string ArchivoManifiesto = "manifiesto.json";

    private static readonly CultureInfo _invariante = CultureInfo.InvariantCulture;
    private static readonly CultureInfo _cultura = CultureInfo.GetCultureInfo("es-VE");
    private static readonly UTF8Encoding _utf8ConBom = new(encoderShouldEmitUTF8Identifier: true);
    private static readonly JsonSerializerOptions _json = new() { WriteIndented = true };
    private static readonly DateTimeOffset _fechaEntradaZip = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public PaqueteGenerado Generar(
        PlantillaExportacionAuditoria plantilla,
        DatosPaqueteAuditoria datos,
        ResumenPaqueteAuditoria resumen,
        SelloPaquete sello)
    {
        ArgumentNullException.ThrowIfNull(plantilla);
        ArgumentNullException.ThrowIfNull(datos);
        ArgumentNullException.ThrowIfNull(resumen);
        ArgumentNullException.ThrowIfNull(sello);

        var archivos = new List<(string Nombre, byte[] Contenido)>();

        var desembolsos = CsvDesembolsos(datos);
        var (netoDesembolsos, filas) = SumarCsv(desembolsos, columnaMoneda: 10, columnaMonto: 9);
        IReadOnlyDictionary<string, decimal>? netoNomina = null;

        archivos.Add(plantilla.FormatoPreferido == FormatoExportacion.Pdf
            ? ("resumen.pdf", ResumenPdf(plantilla, resumen, sello))
            : ("resumen.xlsx", ResumenExcel(plantilla, resumen, sello)));

        if (plantilla.IncluirResumenFondosDesembolsados)
        {
            archivos.Add((ArchivoDesembolsos, desembolsos));
        }

        if (plantilla.IncluirNominasBecarios)
        {
            var nomina = CsvNomina(datos, resumen);
            netoNomina = SumarCsv(nomina, columnaMoneda: 8, columnaMonto: 9).Neto;
            archivos.Add((ArchivoNomina, nomina));
        }

        if (plantilla.IncluirRespaldosContables)
        {
            archivos.Add((ArchivoRespaldos, CsvRespaldos(datos)));
        }

        archivos.Add((ArchivoManifiesto, Manifiesto(plantilla, resumen, sello, archivos)));

        return new PaqueteGenerado(Comprimir(archivos), new SumasArchivosPaquete(netoDesembolsos, filas, netoNomina));
    }

    internal static IReadOnlyList<string> LineasSello(SelloPaquete sello, ResumenPaqueteAuditoria resumen) =>
    [
        $"{GeneradorDocumentoImpacto.TextoSello} · {GeneradorDocumentoImpacto.Fundacion}",
        $"Código de verificación: {ReferenciaPublica.CodigoVerificacion(sello.CodigoVerificacion)}",
        $"Fecha de corte: {Fecha(resumen.FechaCorte)} · Generado: {Fecha(sello.FechaGeneracion)}",
    ];

    private static byte[] CsvDesembolsos(DatosPaqueteAuditoria datos)
    {
        var csv = new StringBuilder();
        csv.AppendLine("evento_origen_id,fecha_hecho,tipo,programa_beca_id,periodo_academico_id,universidad_aliada_id,carrera_id,beca_id,monto,monto_neto,moneda");
        foreach (var m in datos.Movimientos.Where(m => m.EsDesembolso))
        {
            Fila(csv, m.EventoOrigenId, Iso(m.FechaHecho), m.Tipo.ACodigo(), m.ProgramaBecaId, m.PeriodoAcademicoId, m.UniversidadAliadaId, m.CarreraId, m.BecaId, Decimal(m.Monto), Decimal(m.MontoNeto), m.Moneda);
        }

        return _utf8ConBom.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray();
    }

    private static byte[] CsvNomina(DatosPaqueteAuditoria datos, ResumenPaqueteAuditoria resumen)
    {
        var netos = resumen.NetosPorBeca.ToLookup(n => n.BecaId);
        var csv = new StringBuilder();
        csv.AppendLine("beca_id,postulante_estudiante_id,programa_beca_id,periodo_academico_id,universidad_aliada_id,carrera_id,fecha_activacion,estado,moneda,neto_desembolsado");
        foreach (var b in datos.Becas)
        {
            var estado = b.Finalizada ? "FINALIZADA" : "ACTIVA";
            var porMoneda = netos[b.BecaId].ToList();
            if (porMoneda.Count == 0)
            {
                Fila(csv, b.BecaId, b.PostulanteEstudianteId, b.ProgramaBecaId, b.PeriodoAcademicoId, b.UniversidadAliadaId, b.CarreraId, Iso(b.FechaActivacion), estado, string.Empty, Decimal(0m));
                continue;
            }

            foreach (var n in porMoneda)
            {
                Fila(csv, b.BecaId, b.PostulanteEstudianteId, b.ProgramaBecaId, b.PeriodoAcademicoId, b.UniversidadAliadaId, b.CarreraId, Iso(b.FechaActivacion), estado, n.Moneda, Decimal(n.Neto));
            }
        }

        // Desembolsos a becas que no aparecen activadas en el alcance (p. ej. activadas en
        // un periodo anterior): se listan igual para que la nómina sume lo desembolsado.
        var enNomina = datos.Becas.Select(b => b.BecaId).ToHashSet();
        foreach (var n in resumen.NetosPorBeca.Where(n => !enNomina.Contains(n.BecaId)))
        {
            Fila(csv, n.BecaId, null, null, null, null, null, string.Empty, "SIN_ACTIVACION_EN_ALCANCE", n.Moneda, Decimal(n.Neto));
        }

        return _utf8ConBom.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray();
    }

    private static byte[] CsvRespaldos(DatosPaqueteAuditoria datos)
    {
        var csv = new StringBuilder();
        csv.AppendLine("evento_origen_id,microservicio_origen,tipo,fecha_hecho,fecha_recepcion,programa_beca_id,periodo_academico_id,universidad_aliada_id,beca_id,donante_id,monto,moneda");
        foreach (var m in datos.Movimientos)
        {
            Fila(csv, m.EventoOrigenId, m.MicroservicioOrigen, m.Tipo.ACodigo(), Iso(m.FechaHecho), Iso(m.FechaRecepcion), m.ProgramaBecaId, m.PeriodoAcademicoId, m.UniversidadAliadaId, m.BecaId, m.DonanteId, Decimal(m.Monto), m.Moneda);
        }

        return _utf8ConBom.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray();
    }

    /// <summary>
    /// Vuelve a leer un CSV generado y suma la columna de monto por moneda.
    /// </summary>
    internal static (IReadOnlyDictionary<string, decimal> Neto, int Filas) SumarCsv(byte[] contenido, int columnaMoneda, int columnaMonto)
    {
        var texto = Encoding.UTF8.GetString(contenido).TrimStart('\uFEFF');
        var sumas = new SortedDictionary<string, decimal>(StringComparer.Ordinal);
        var filas = 0;
        foreach (var linea in texto.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Skip(1))
        {
            var celdas = linea.Split(',');
            filas++;
            var moneda = celdas[columnaMoneda];
            if (moneda.Length == 0)
            {
                continue;
            }

            sumas[moneda] = sumas.GetValueOrDefault(moneda) + decimal.Parse(celdas[columnaMonto], NumberStyles.Number, _invariante);
        }

        return (sumas, filas);
    }

    private static byte[] ResumenPdf(PlantillaExportacionAuditoria plantilla, ResumenPaqueteAuditoria resumen, SelloPaquete sello)
    {
        using var documento = new PdfDocument();
        documento.Info.Title = $"{Titulo} - {plantilla.NombrePlantilla}";
        documento.Info.Author = GeneradorDocumentoImpacto.Fundacion;
        var lienzo = new LienzoPdf(documento, $"{GeneradorDocumentoImpacto.Fundacion} · {Titulo}");

        lienzo.Titulo(GeneradorDocumentoImpacto.Fundacion, 20);
        lienzo.Titulo(Titulo.ToUpper(_cultura), 13);
        lienzo.Espacio(6);
        foreach (var (etiqueta, valor) in Cabecera(plantilla, resumen, sello))
        {
            lienzo.Linea($"{etiqueta}: {valor}");
        }

        lienzo.Seccion("Fondos por moneda");
        if (resumen.Totales.Count == 0)
        {
            lienzo.Linea("Sin movimientos de fondos en el alcance.");
        }

        foreach (var t in resumen.Totales)
        {
            lienzo.Linea($"{t.Moneda}: presupuesto {Monto(t.PresupuestoAsignado)} · aportes {Monto(t.AportesDonantes)} · desembolsado {Monto(t.DesembolsadoConfirmado)} · revertido {Monto(t.DesembolsadoRevertido)} · neto {Monto(t.Neto)}");
        }

        lienzo.Seccion("Conteos");
        lienzo.Linea($"Movimientos de fondos: {resumen.NumeroMovimientos}");
        lienzo.Linea($"Desembolsos: {resumen.NumeroDesembolsos}");
        lienzo.Linea($"Becarios: {resumen.NumeroBecarios}");
        lienzo.Espacio(6);
        lienzo.Nota("El neto de cada moneda coincide con la suma de la columna monto_neto de desembolsos.csv y con la nómina de becarios. La huella SHA-256 de cada archivo figura en manifiesto.json y la del ZIP en la constancia consultable por el código de verificación.");
        lienzo.Sello(LineasSello(sello, resumen));
        lienzo.Cerrar();

        using var salida = new MemoryStream();
        documento.Save(salida, false);
        return salida.ToArray();
    }

    private static byte[] ResumenExcel(PlantillaExportacionAuditoria plantilla, ResumenPaqueteAuditoria resumen, SelloPaquete sello)
    {
        using var libro = new XLWorkbook();
        libro.Properties.Title = $"{Titulo} - {plantilla.NombrePlantilla}";
        libro.Properties.Author = GeneradorDocumentoImpacto.Fundacion;
        var hoja = libro.Worksheets.Add("Resumen");
        hoja.Column(1).Width = 26;
        for (var c = 2; c <= 6; c++)
        {
            hoja.Column(c).Width = 18;
        }

        var fila = 1;
        hoja.Cell(fila, 1).Value = GeneradorDocumentoImpacto.Fundacion;
        hoja.Cell(fila++, 1).Style.Font.SetBold().Font.SetFontSize(16);
        hoja.Cell(fila++, 1).Value = Titulo;
        foreach (var linea in LineasSello(sello, resumen))
        {
            hoja.Cell(fila, 1).Value = linea;
            hoja.Range(fila, 1, fila, 6).Style.Fill.SetBackgroundColor(XLColor.FromArgb(221, 235, 247));
            fila++;
        }

        fila++;
        foreach (var (etiqueta, valor) in Cabecera(plantilla, resumen, sello))
        {
            hoja.Cell(fila, 1).Value = etiqueta;
            hoja.Cell(fila, 1).Style.Font.SetBold();
            hoja.Cell(fila++, 2).Value = valor;
        }

        fila++;
        string[] titulos = ["Moneda", "Presupuesto asignado", "Aportes de donantes", "Desembolsado", "Revertido", "Neto desembolsado"];
        for (var c = 0; c < titulos.Length; c++)
        {
            hoja.Cell(fila, c + 1).Value = titulos[c];
            hoja.Cell(fila, c + 1).Style.Font.SetBold();
        }

        fila++;
        foreach (var t in resumen.Totales)
        {
            hoja.Cell(fila, 1).Value = t.Moneda;
            hoja.Cell(fila, 2).Value = t.PresupuestoAsignado;
            hoja.Cell(fila, 3).Value = t.AportesDonantes;
            hoja.Cell(fila, 4).Value = t.DesembolsadoConfirmado;
            hoja.Cell(fila, 5).Value = t.DesembolsadoRevertido;
            hoja.Cell(fila, 6).Value = t.Neto;
            hoja.Range(fila, 2, fila, 6).Style.NumberFormat.Format = "#,##0.00";
            fila++;
        }

        fila++;
        hoja.Cell(fila, 1).Value = "Movimientos de fondos";
        hoja.Cell(fila++, 2).Value = resumen.NumeroMovimientos;
        hoja.Cell(fila, 1).Value = "Desembolsos";
        hoja.Cell(fila++, 2).Value = resumen.NumeroDesembolsos;
        hoja.Cell(fila, 1).Value = "Becarios";
        hoja.Cell(fila, 2).Value = resumen.NumeroBecarios;

        hoja.Protect();
        using var salida = new MemoryStream();
        libro.SaveAs(salida);
        return salida.ToArray();
    }

    private static IReadOnlyList<(string Etiqueta, string Valor)> Cabecera(PlantillaExportacionAuditoria p, ResumenPaqueteAuditoria resumen, SelloPaquete sello) =>
    [
        ("Plantilla", p.NombrePlantilla),
        ("Periodos académicos", Lista(p.PeriodosAcademicosIds, ReferenciaPublica.Periodo)),
        ("Programas", Lista(p.ProgramasIds, ReferenciaPublica.Programa)),
        ("Donantes", Lista(p.DonantesIds, ReferenciaPublica.Donante)),
        ("Universidades", Lista(p.UniversidadesIds, ReferenciaPublica.Universidad)),
        ("Fecha de corte de los datos", Fecha(resumen.FechaCorte)),
        ("Código de verificación", ReferenciaPublica.CodigoVerificacion(sello.CodigoVerificacion)),
    ];

    private static byte[] Manifiesto(
        PlantillaExportacionAuditoria plantilla,
        ResumenPaqueteAuditoria resumen,
        SelloPaquete sello,
        IReadOnlyList<(string Nombre, byte[] Contenido)> archivos)
    {
        var manifiesto = new
        {
            codigoVerificacion = sello.CodigoVerificacion,
            codigoVerificacionLegible = ReferenciaPublica.CodigoVerificacion(sello.CodigoVerificacion),
            fundacion = GeneradorDocumentoImpacto.Fundacion,
            plantillaId = plantilla.Id,
            plantilla = plantilla.NombrePlantilla,
            periodosAcademicosIds = plantilla.PeriodosAcademicosIds,
            programasIds = plantilla.ProgramasIds,
            donantesIds = plantilla.DonantesIds,
            universidadesIds = plantilla.UniversidadesIds,
            fechaCorte = resumen.FechaCorte,
            fechaGeneracion = sello.FechaGeneracion,
            totales = resumen.Totales.Select(t => new
            {
                moneda = t.Moneda,
                presupuestoAsignado = t.PresupuestoAsignado,
                aportesDonantes = t.AportesDonantes,
                desembolsadoConfirmado = t.DesembolsadoConfirmado,
                desembolsadoRevertido = t.DesembolsadoRevertido,
                netoDesembolsado = t.Neto,
            }),
            numeroMovimientos = resumen.NumeroMovimientos,
            numeroDesembolsos = resumen.NumeroDesembolsos,
            numeroBecarios = resumen.NumeroBecarios,
            archivos = archivos.Select(a => new
            {
                nombre = a.Nombre,
                bytes = a.Contenido.LongLength,
                sha256 = Convert.ToHexStringLower(SHA256.HashData(a.Contenido)),
            }),
        };

        return JsonSerializer.SerializeToUtf8Bytes(manifiesto, _json);
    }

    private static byte[] Comprimir(IReadOnlyList<(string Nombre, byte[] Contenido)> archivos)
    {
        using var salida = new MemoryStream();
        using (var zip = new ZipArchive(salida, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (nombre, contenido) in archivos)
            {
                var entrada = zip.CreateEntry(nombre, CompressionLevel.Optimal);
                entrada.LastWriteTime = _fechaEntradaZip;
                using var flujo = entrada.Open();
                flujo.Write(contenido);
            }
        }

        return salida.ToArray();
    }

    private static void Fila(StringBuilder csv, params object?[] celdas)
        => csv.AppendLine(string.Join(',', celdas.Select(Celda)));

    private static string Celda(object? valor)
    {
        var texto = valor switch
        {
            null => string.Empty,
            Guid g => g.ToString("D"),
            IFormattable f => f.ToString(null, _invariante),
            _ => valor.ToString() ?? string.Empty,
        };

        // Los valores son códigos, UUID, fechas ISO y montos; se neutralizan comas,
        // comillas y saltos de línea, y fórmulas que una hoja de cálculo pudiera ejecutar.
        texto = texto.Replace(',', ' ').Replace('"', ' ').Replace('\n', ' ').Replace('\r', ' ');
        return texto.Length > 0 && texto[0] is '=' or '+' or '@' ? $"'{texto}" : texto;
    }

    private static string Iso(DateTimeOffset fecha) => fecha.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", _invariante);

    private static string Decimal(decimal monto) => monto.ToString("0.00", _invariante);

    private static string Monto(decimal monto) => monto.ToString("N2", _cultura);

    private static string Fecha(DateTimeOffset fecha) => fecha.UtcDateTime.ToString("dd/MM/yyyy HH:mm 'UTC'", _cultura);

    private static string Lista(Guid[] ids, Func<Guid, string> folio)
        => ids.Length == 0 ? "Todos" : string.Join(", ", ids.Select(folio));
}
