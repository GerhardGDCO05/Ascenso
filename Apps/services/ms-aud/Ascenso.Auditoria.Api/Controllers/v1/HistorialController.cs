using Ascenso.Auditoria.Api.Seguridad;
using Ascenso.Auditoria.Application.Comun;
using Ascenso.Auditoria.Application.Historial.Consultas;
using Ascenso.Auditoria.Application.Historial.Consultas.BuscarBecarios;
using Ascenso.Auditoria.Application.Historial.Consultas.ObtenerHistorialIntegral;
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
    private readonly ObtenerHistorialIntegralQueryHandler _obtenerHistorialIntegral;
    private readonly BuscarBecariosQueryHandler _buscarBecarios;

    public HistorialController(
        ObtenerMiHistorialQueryHandler obtenerMiHistorial,
        ObtenerHistorialIntegralQueryHandler obtenerHistorialIntegral,
        BuscarBecariosQueryHandler buscarBecarios)
    {
        _obtenerMiHistorial = obtenerMiHistorial ?? throw new ArgumentNullException(nameof(obtenerMiHistorial));
        _obtenerHistorialIntegral = obtenerHistorialIntegral ?? throw new ArgumentNullException(nameof(obtenerHistorialIntegral));
        _buscarBecarios = buscarBecarios ?? throw new ArgumentNullException(nameof(buscarBecarios));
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

    /// <summary>
    /// HU-28B: ficha completa de una persona con todas sus becas, sus hechos (opcionalmente
    /// de un periodo) y la alerta de doble beneficio. La consulta queda registrada.
    /// </summary>
    [HttpGet("becarios/{postulanteId:guid}")]
    [Authorize(Policy = PoliticasHistorial.Leer)]
    [ProducesResponseType(typeof(FichaHistorialDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<FichaHistorialDto>> ObtenerHistorialIntegral(
        Guid postulanteId,
        [FromQuery] Guid? periodoId,
        [FromQuery] int pagina = 1,
        [FromQuery] int tamanoPagina = 50,
        CancellationToken cancellationToken = default)
    {
        if (!Guid.TryParse(User.FindFirst(PoliticasHistorial.ClaimUsuario)?.Value, out var consultorId))
        {
            return Forbid();
        }

        return Ok(await _obtenerHistorialIntegral.HandleAsync(
            new ObtenerHistorialIntegralQuery(postulanteId, consultorId, RolesDelUsuario(), periodoId, pagina, tamanoPagina),
            cancellationToken));
    }

    /// <summary>
    /// HU-28B: becas de un programa y/o periodo académico con su último estado.
    /// La consulta queda registrada.
    /// </summary>
    [HttpGet("becarios")]
    [Authorize(Policy = PoliticasHistorial.Leer)]
    [ProducesResponseType(typeof(PaginaResultado<EstadoBecaDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PaginaResultado<EstadoBecaDto>>> BuscarBecarios(
        [FromQuery] Guid? programaId,
        [FromQuery] Guid? periodoId,
        [FromQuery] int pagina = 1,
        [FromQuery] int tamanoPagina = 20,
        CancellationToken cancellationToken = default)
    {
        if (!Guid.TryParse(User.FindFirst(PoliticasHistorial.ClaimUsuario)?.Value, out var consultorId))
        {
            return Forbid();
        }

        return Ok(await _buscarBecarios.HandleAsync(
            new BuscarBecariosQuery(programaId, periodoId, consultorId, RolesDelUsuario(), pagina, tamanoPagina),
            cancellationToken));
    }

    private string[] RolesDelUsuario()
        => User.FindAll(PoliticasHistorial.ClaimRoles).Select(claim => claim.Value).ToArray();
}
