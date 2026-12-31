using Ascenso.Auditoria.Api.Seguridad;
using Ascenso.Auditoria.Application.Reportes.Financiero;
using Ascenso.Auditoria.Domain.Comun;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Auditoria.Api.Controllers.v1;

[ApiController]
[Route("api/v1/reportes/programas/{programaId:guid}/financiero")]
[Authorize(Policy = PermisosReportes.Financiero)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
[ProducesResponseType(StatusCodes.Status404NotFound)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ReporteFinancieroController(ReporteFinancieroHandler handler) : ControllerBase
{
    private const string Excel = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    /// <summary>Último corte recibido de MS-PRG, con los importes liberados por revocación del periodo.</summary>
    [HttpGet]
    [ProducesResponseType<ReporteFinancieroPrograma>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Consultar(Guid programaId, CancellationToken cancelacion)
    {
        if (!PuedeConsultar(programaId))
        {
            return Forbid();
        }

        var reporte = await handler.ConsultarAsync(programaId, cancelacion);
        return reporte is null ? NotFound() : Ok(reporte);
    }

    /// <summary>Archivo agregado para compartir con un donante, sin identificadores de personas.</summary>
    [HttpGet("exportacion")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK, Excel)]
    public async Task<IActionResult> Exportar(Guid programaId, CancellationToken cancelacion)
    {
        if (!PuedeConsultar(programaId) || !Guid.TryParse(User.FindFirst("sub")?.Value, out var autor))
        {
            return Forbid();
        }

        var archivo = await handler.ExportarAsync(programaId, autor, cancelacion);
        return archivo is null ? NotFound() : File(archivo, Excel, $"estado-financiero-{ReferenciaPublica.Programa(programaId).ToLowerInvariant()}.xlsx");
    }

    private bool PuedeConsultar(Guid programaId) =>
        programaId != Guid.Empty && (User.IsInRole("DIRECCION") || User.IsInRole("ADMIN_FINANCIERO")
        || User.FindAll("programa_ids").Any(c => Guid.TryParse(c.Value, out var id) && id == programaId));
}
