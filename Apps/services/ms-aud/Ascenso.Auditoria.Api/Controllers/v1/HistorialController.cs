using Ascenso.Auditoria.Api.Seguridad;
using Ascenso.Auditoria.Application.Comun;
using Ascenso.Auditoria.Application.Historial.Consultas;
using Ascenso.Auditoria.Application.Historial.Consultas.ObtenerMiHistorial;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Auditoria.Api.Controllers.v1;

/// <summary>
/// Historial longitudinal del becario (RF-28). Solo lectura.
/// </summary>
[ApiController]
[Route("api/v1/historial")]
public sealed class HistorialController : ControllerBase
{
    private readonly ObtenerMiHistorialQueryHandler _obtenerMiHistorial;

    public HistorialController(ObtenerMiHistorialQueryHandler obtenerMiHistorial)
    {
        _obtenerMiHistorial = obtenerMiHistorial ?? throw new ArgumentNullException(nameof(obtenerMiHistorial));
    }

    /// <summary>
    /// HU-28A: línea de tiempo del becario en sesión, del hecho más reciente al más antiguo.
    /// El postulante se toma del claim <c>postulante_id</c>, nunca de la URL.
    /// </summary>
    [HttpGet("mi-historial")]
    [Authorize(Policy = PoliticasHistorial.LeerPropio)]
    [ProducesResponseType(typeof(PaginaResultado<HechoHistorialDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PaginaResultado<HechoHistorialDto>>> ObtenerMiHistorial(
        [FromQuery] int pagina = 1,
        [FromQuery] int tamanoPagina = 50,
        CancellationToken cancellationToken = default)
    {
        if (!Guid.TryParse(User.FindFirst(PoliticasHistorial.ClaimPostulante)?.Value, out var postulanteId))
        {
            return Forbid();
        }

        return Ok(await _obtenerMiHistorial.HandleAsync(
            new ObtenerMiHistorialQuery(postulanteId, pagina, tamanoPagina),
            cancellationToken));
    }
}
