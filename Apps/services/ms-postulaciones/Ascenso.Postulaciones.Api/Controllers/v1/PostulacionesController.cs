using Ascenso.Postulaciones.Application.Postulaciones.Consultas.ListarMisPostulaciones;
using Ascenso.Postulaciones.Application.Postulaciones.Consultas.ObtenerMiPostulacion;
using Ascenso.Postulaciones.Application.Postulaciones.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Postulaciones.Api.Controllers.v1;

[ApiController]
[Authorize]
[Route("api/v1/postulaciones")]
public sealed class PostulacionesController : ControllerBase
{
    private readonly ListarMisPostulacionesQueryHandler _listarMiasHandler;
    private readonly ObtenerMiPostulacionQueryHandler _obtenerMiaHandler;

    public PostulacionesController(
        ListarMisPostulacionesQueryHandler listarMiasHandler,
        ObtenerMiPostulacionQueryHandler obtenerMiaHandler)
    {
        _listarMiasHandler = listarMiasHandler
            ?? throw new ArgumentNullException(nameof(listarMiasHandler));
        _obtenerMiaHandler = obtenerMiaHandler
            ?? throw new ArgumentNullException(nameof(obtenerMiaHandler));
    }

    [HttpGet("mias")]
    [ProducesResponseType(typeof(IReadOnlyList<PostulacionResumenDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IReadOnlyList<PostulacionResumenDto>>> ListarMias(
        CancellationToken cancellationToken = default)
    {
        var resultado = await _listarMiasHandler.HandleAsync(
            new ListarMisPostulacionesQuery(),
            cancellationToken);

        return Ok(resultado);
    }

    [HttpGet("{postulacionId:guid}")]
    [ProducesResponseType(typeof(PostulacionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PostulacionDto>> ObtenerPorId(
        Guid postulacionId,
        CancellationToken cancellationToken = default)
    {
        var resultado = await _obtenerMiaHandler.HandleAsync(
            new ObtenerMiPostulacionQuery(postulacionId),
            cancellationToken);

        return Ok(resultado);
    }
}
