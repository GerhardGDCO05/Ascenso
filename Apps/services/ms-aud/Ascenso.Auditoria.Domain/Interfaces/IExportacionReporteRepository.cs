using Ascenso.Auditoria.Domain.Reportes.Agregados;

namespace Ascenso.Auditoria.Domain.Interfaces;

/// <summary>
/// Puerto de las constancias de exportación de reportes de impacto (HU-33B). Solo agrega.
/// </summary>
public interface IExportacionReporteRepository
{
    Task<ExportacionReporteImpacto?> ObtenerPorIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task AgregarAsync(ExportacionReporteImpacto exportacion, CancellationToken cancellationToken = default);
}
