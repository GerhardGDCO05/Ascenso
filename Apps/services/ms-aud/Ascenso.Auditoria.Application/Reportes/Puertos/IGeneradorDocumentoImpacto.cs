using Ascenso.Auditoria.Domain.Reportes.Enums;
using Ascenso.Auditoria.Domain.Reportes.ObjetosValor;

namespace Ascenso.Auditoria.Application.Reportes.Puertos;

/// <summary>
/// Datos del sello institucional que se imprime en cada reporte exportado.
/// </summary>
public sealed record SelloInstitucional(
    Guid CodigoVerificacion,
    DateTimeOffset FechaGeneracion,
    Guid? PeriodoAcademicoId,
    Guid? ProgramaBecaId);

/// <summary>
/// Puerto que convierte un reporte de impacto en un archivo PDF o Excel (HU-33B).
/// </summary>
public interface IGeneradorDocumentoImpacto
{
    byte[] Generar(ReporteImpactoDonante reporte, SelloInstitucional sello, FormatoExportacion formato);
}
