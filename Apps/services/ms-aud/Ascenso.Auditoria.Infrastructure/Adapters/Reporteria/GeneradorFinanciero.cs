using Ascenso.Auditoria.Application.Reportes.Financiero;
using Ascenso.Auditoria.Domain.Comun;
using ClosedXML.Excel;

namespace Ascenso.Auditoria.Infrastructure.Adapters.Reporteria;

public sealed class GeneradorFinanciero : IGeneradorFinanciero
{
    public byte[] Generar(ReporteFinancieroPrograma reporte)
    {
        ArgumentNullException.ThrowIfNull(reporte);
        var c = reporte.Corte;
        using var libro = new XLWorkbook();
        var hoja = libro.AddWorksheet("Estado financiero");
        hoja.Column(1).Width = 43;
        hoja.Column(2).Width = 42;
        hoja.Cell(1, 1).Value = "ASCENSO · Estado financiero por programa";
        hoja.Range("A1:B1").Merge();
        hoja.Cell(2, 1).Value = "Programa";
        hoja.Cell(2, 2).Value = ReferenciaPublica.Programa(c.ProgramaBecaId);
        hoja.Cell(3, 1).Value = "Periodo";
        hoja.Cell(3, 2).Value = Guid.TryParse(c.PeriodoAcademicoId, out var periodo) ? ReferenciaPublica.Periodo(periodo) : c.PeriodoAcademicoId;
        hoja.Cell(4, 1).Value = "Corte UTC";
        hoja.Cell(4, 2).Value = c.FechaCorte.UtcDateTime;
        hoja.Cell(4, 2).Style.DateFormat.Format = "yyyy-mm-dd hh:mm:ss";
        hoja.Cell(5, 1).Value = "Versión";
        hoja.Cell(5, 2).Value = c.Version;
        hoja.Cell(6, 1).Value = "Presupuesto";
        hoja.Cell(6, 2).Value = c.Moneda;
        var fila = 7;
        void Agregar(string concepto, decimal valor)
        {
            hoja.Cell(fila, 1).Value = concepto;
            hoja.Cell(fila++, 2).Value = valor;
        }

        Agregar("Total asignado", c.PresupuestoTotalAsignado);
        Agregar("Desembolsado", c.MontoDesembolsadoEjecutado);
        Agregar("Comprometido", c.Comprometido);
        Agregar("   Ofertas pendientes", c.ComprometidoOfertasPendientes);
        Agregar("   Becas activas", c.ComprometidoBecasActivas);
        Agregar("   Becas suspendidas", c.ComprometidoBecasSuspendidas);
        Agregar("   Renovaciones en curso", c.ReservasRenovacionEnCurso);
        Agregar("Disponible", c.PresupuestoDisponible);
        Agregar("Liberado por revocaciones (informativo)", reporte.LiberadoRevocadas);
        hoja.Range("B7:B15").Style.NumberFormat.Format = "#,##0.00";
        hoja.Cell(fila++, 1).Value = "Cupos";
        Agregar("Total", c.CupoTotal);
        Agregar("Ocupados activos", c.CuposOcupadosActivos);
        Agregar("Suspendidos", c.CuposSuspendidos);
        Agregar("Retenidos en ofertas", c.CuposRetenidosEnOfertas);
        Agregar("Disponibles", c.CuposDisponibles);
        foreach (var n in new[] { 1, 6, 16 })
        {
            hoja.Range(n, 1, n, 2).Style.Fill.SetBackgroundColor(XLColor.FromHtml("#1F4E79")).Font.SetFontColor(XLColor.White).Font.SetBold();
        }

        hoja.Range("A14:B14").Style.Font.SetBold();
        using var salida = new MemoryStream();
        libro.SaveAs(salida);
        return salida.ToArray();
    }
}
