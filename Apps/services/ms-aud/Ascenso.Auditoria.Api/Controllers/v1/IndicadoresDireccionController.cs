using Ascenso.Auditoria.Api.Seguridad;
using Ascenso.Auditoria.Application.Indicadores.Consultas.ObtenerIndicadoresDireccion;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Auditoria.Api.Controllers.v1;

/// <summary>
/// Panel de indicadores en tiempo real para la Dirección (RF-40 / HU 40.1).
/// Solo lectura sobre el pool aislado de reportería y protegido con PBAC + 2FA (<c>RN-PLT-01</c>).
/// </summary>
[ApiController]
[Route("api/v1/indicadores")]
[Authorize(Policy = PoliticasIndicadoresDireccion.PoliticaIndicadoresDireccion)]
public sealed class IndicadoresDireccionController : ControllerBase
{
    private readonly ObtenerIndicadoresDireccionQueryHandler _obtenerIndicadores;

    public IndicadoresDireccionController(ObtenerIndicadoresDireccionQueryHandler obtenerIndicadores)
    {
        _obtenerIndicadores = obtenerIndicadores
            ?? throw new ArgumentNullException(nameof(obtenerIndicadores));
    }

    /// <summary>
    /// HU 40.1: obtiene el resumen ejecutivo global y el desglose por programa y periodo académico
    /// con presupuestos separados por moneda, filtrables por periodo, programa y moneda ISO 4217.
    /// </summary>
    [HttpGet("direccion")]
    [ProducesResponseType(typeof(PanelIndicadoresDireccionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PanelIndicadoresDireccionDto>> ObtenerIndicadoresDireccion(
        [FromQuery] Guid? periodoAcademicoId,
        [FromQuery] Guid? programaBecaId,
        [FromQuery] string? moneda,
        CancellationToken cancellationToken = default)
        => Ok(await _obtenerIndicadores.HandleAsync(
            new ObtenerIndicadoresDireccionQuery(periodoAcademicoId, programaBecaId, moneda),
            cancellationToken));
}
