using Ascenso.Auditoria.Application.Reportes.Consultas.ObtenerPanelInstitucional;

namespace Ascenso.Auditoria.Application.Reportes.Puertos;

/// <summary>
/// Puerto de lectura de la reportería institucional (lado de consulta de CQRS-Lite).
/// </summary>
public interface IReporteInstitucionalLectura
{
    Task<PanelInstitucionalDto> ObtenerPanelAsync(
        FiltroPanelInstitucional filtro,
        DateTimeOffset fechaCorte,
        CancellationToken cancellationToken = default);
}
