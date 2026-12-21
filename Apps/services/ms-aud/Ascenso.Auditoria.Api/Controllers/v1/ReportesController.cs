using Ascenso.Auditoria.Api.Seguridad;
using Ascenso.Auditoria.Application.Reportes.Consultas.ObtenerPanelInstitucional;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Auditoria.Api.Controllers.v1;

/// <summary>
/// Reportería institucional de MS-AUD (RF-34). Solo lectura.
/// </summary>
[ApiController]
[Route("api/v1/reportes")]
public sealed class ReportesController : ControllerBase
{
    private readonly ObtenerPanelInstitucionalQueryHandler _obtenerPanel;

    public ReportesController(ObtenerPanelInstitucionalQueryHandler obtenerPanel)
    {
        _obtenerPanel = obtenerPanel ?? throw new ArgumentNullException(nameof(obtenerPanel));
    }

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
