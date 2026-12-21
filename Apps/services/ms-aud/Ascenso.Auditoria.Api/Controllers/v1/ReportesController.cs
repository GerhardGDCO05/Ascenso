using Ascenso.Auditoria.Api.Seguridad;
using Ascenso.Auditoria.Application.Reportes.Consultas.ObtenerPanelInstitucional;
using Ascenso.Auditoria.Application.Reportes.Consultas.ObtenerReporteImpactoDonante;
using Ascenso.Auditoria.Domain.Reportes.ObjetosValor;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Auditoria.Api.Controllers.v1;

/// <summary>
/// Reportería institucional (RF-34) y de impacto a donantes (RF-33) de MS-AUD. Solo lectura.
/// </summary>
[ApiController]
[Route("api/v1/reportes")]
public sealed class ReportesController : ControllerBase
{
    private readonly ObtenerPanelInstitucionalQueryHandler _obtenerPanel;
    private readonly ObtenerReporteImpactoDonanteQueryHandler _obtenerImpacto;

    public ReportesController(
        ObtenerPanelInstitucionalQueryHandler obtenerPanel,
        ObtenerReporteImpactoDonanteQueryHandler obtenerImpacto)
    {
        _obtenerPanel = obtenerPanel ?? throw new ArgumentNullException(nameof(obtenerPanel));
        _obtenerImpacto = obtenerImpacto ?? throw new ArgumentNullException(nameof(obtenerImpacto));
    }

    /// <summary>
    /// HU-33A: reporte de impacto de un donante con datos agregados y anonimizados.
    /// Solo incluye casos individuales de becarios con consentimiento vigente para ese donante.
    /// </summary>
    [HttpGet("donantes/{donanteId:guid}/impacto")]
    [Authorize(Policy = PermisosReportes.LeerImpactoDonante)]
    [ProducesResponseType(typeof(ReporteImpactoDonante), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<ReporteImpactoDonante>> ObtenerReporteImpactoDonante(
        Guid donanteId,
        [FromQuery] Guid? periodoId,
        [FromQuery] Guid? programaId,
        CancellationToken cancellationToken = default)
        => Ok(await _obtenerImpacto.HandleAsync(
            new ObtenerReporteImpactoDonanteQuery(donanteId, periodoId, programaId),
            cancellationToken));

    /// <summary>
    /// HU-34A: indicadores globales de todos los programas con filtros por periodo,
    /// universidad aliada, carrera y programa, y balance presupuesto vs. desembolsado.
    /// </summary>
    [HttpGet("institucional")]
    [Authorize(Policy = PermisosReportes.LeerInstitucional)]
    [ProducesResponseType(typeof(PanelInstitucionalDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PanelInstitucionalDto>> ObtenerPanelInstitucional(
        [FromQuery] Guid? periodoId,
        [FromQuery] Guid? universidadId,
        [FromQuery] Guid? carreraId,
        [FromQuery] Guid? programaId,
        CancellationToken cancellationToken = default)
        => Ok(await _obtenerPanel.HandleAsync(
            new ObtenerPanelInstitucionalQuery(periodoId, universidadId, carreraId, programaId),
            cancellationToken));
}
