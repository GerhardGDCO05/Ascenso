using Ascenso.Auditoria.Api.Seguridad;
using Ascenso.Auditoria.Application.Reportes.Comandos.ExportarReporteImpacto;
using Ascenso.Auditoria.Application.Reportes.Consultas.ObtenerExportacion;
using Ascenso.Auditoria.Application.Reportes.Consultas.ObtenerPanelInstitucional;
using Ascenso.Auditoria.Application.Reportes.Consultas.ObtenerReporteImpactoDonante;
using Ascenso.Auditoria.Domain.Comun;
using Ascenso.Auditoria.Domain.Reportes.Enums;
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
    private readonly ExportarReporteImpactoCommandHandler _exportarImpacto;
    private readonly ObtenerExportacionQueryHandler _obtenerExportacion;

    public ReportesController(
        ObtenerPanelInstitucionalQueryHandler obtenerPanel,
        ObtenerReporteImpactoDonanteQueryHandler obtenerImpacto,
        ExportarReporteImpactoCommandHandler exportarImpacto,
        ObtenerExportacionQueryHandler obtenerExportacion)
    {
        _obtenerPanel = obtenerPanel ?? throw new ArgumentNullException(nameof(obtenerPanel));
        _obtenerImpacto = obtenerImpacto ?? throw new ArgumentNullException(nameof(obtenerImpacto));
        _exportarImpacto = exportarImpacto ?? throw new ArgumentNullException(nameof(exportarImpacto));
        _obtenerExportacion = obtenerExportacion ?? throw new ArgumentNullException(nameof(obtenerExportacion));
    }

    /// <summary>
    /// HU-33B: descarga el reporte de impacto en PDF o Excel (<c>formato=pdf|xlsx</c>) con el
    /// sello institucional, el código de verificación y la fecha de corte. La exportación
    /// queda registrada con la huella SHA-256 del archivo.
    /// </summary>
    [HttpGet("donantes/{donanteId:guid}/impacto/exportacion")]
    [Authorize(Policy = PermisosReportes.ExportarImpactoDonante)]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ExportarReporteImpactoDonante(
        Guid donanteId,
        [FromQuery] string formato,
        [FromQuery] Guid? periodoId,
        [FromQuery] Guid? programaId,
        CancellationToken cancellationToken = default)
    {
        if (!CodigoFormatoExportacion.TryDesdeCodigo(formato, out var formatoExportacion))
        {
            return Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: FormatoInvalido,
                detail: "El formato debe ser pdf o xlsx.",
                extensions: new Dictionary<string, object?> { ["codigo"] = FormatoInvalido });
        }

        if (!Guid.TryParse(User.FindFirst(PoliticasHistorial.ClaimUsuario)?.Value, out var usuarioId))
        {
            return Forbid();
        }

        var archivo = await _exportarImpacto.HandleAsync(
            new ExportarReporteImpactoCommand(donanteId, formatoExportacion, usuarioId, periodoId, programaId),
            cancellationToken);

        Response.Headers["X-Codigo-Verificacion"] = ReferenciaPublica.CodigoVerificacion(archivo.ExportacionId);
        Response.Headers["X-Hash-Sha256"] = archivo.HashSha256;
        return File(archivo.Contenido, archivo.TipoMime, archivo.NombreArchivo);
    }

    /// <summary>
    /// HU-33B: constancia de un reporte exportado, para comprobar con su huella que el
    /// archivo recibido es auténtico.
    /// </summary>
    [HttpGet("exportaciones/{codigoVerificacion}")]
    [Authorize(Policy = PermisosReportes.LeerImpactoDonante)]
    [ProducesResponseType(typeof(ExportacionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ExportacionDto>> ObtenerExportacion(
        string codigoVerificacion,
        CancellationToken cancellationToken = default)
    {
        if (!ReferenciaPublica.IntentarLeerCodigoVerificacion(codigoVerificacion, out var exportacionId))
        {
            return CodigoNoReconocido();
        }

        return Ok(await _obtenerExportacion.HandleAsync(new ObtenerExportacionQuery(exportacionId), cancellationToken));
    }

    private NotFoundObjectResult CodigoNoReconocido() => NotFound(new ProblemDetails
    {
        Status = StatusCodes.Status404NotFound,
        Title = "Código de verificación no reconocido",
        Detail = "Revisa el código impreso en el documento (VER-…).",
    });

    private const string FormatoInvalido = "FORMATO_EXPORTACION_INVALIDO";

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
