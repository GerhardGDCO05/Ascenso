using Ascenso.Postulaciones.Api.Seguridad;
using Ascenso.Postulaciones.Application.Consolidacion.Consultas.ConsultarAdjudicabilidadPostulacion;
using Ascenso.Postulaciones.Application.Consolidacion.DTOs;
using Ascenso.Postulaciones.Application.Postulaciones.Consultas.VerificarTitularidadPostulacion;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Postulaciones.Api.Controllers.Internal.v1;

[ApiController]
[Route("internal/v1/postulaciones")]
public sealed class PostulacionesInternasController : ControllerBase
{
    private readonly ConsultarAdjudicabilidadPostulacionQueryHandler _consultarAdjudicabilidadHandler;
    private readonly VerificarTitularidadPostulacionQueryHandler _verificarTitularidadHandler;

    public PostulacionesInternasController(
        ConsultarAdjudicabilidadPostulacionQueryHandler consultarAdjudicabilidadHandler,
        VerificarTitularidadPostulacionQueryHandler verificarTitularidadHandler)
    {
        _consultarAdjudicabilidadHandler = consultarAdjudicabilidadHandler
            ?? throw new ArgumentNullException(nameof(consultarAdjudicabilidadHandler));
        _verificarTitularidadHandler = verificarTitularidadHandler
            ?? throw new ArgumentNullException(nameof(verificarTitularidadHandler));
    }

    [HttpGet("{postulacionId:guid}/adjudicable")]
    [Authorize(Policy = PoliticasAutorizacionConsolidacion.ConsultaAdjudicabilidadInterna)]
    [ProducesResponseType(typeof(AdjudicabilidadPostulacionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AdjudicabilidadPostulacionDto>> ConsultarAdjudicabilidad(
        [FromRoute] Guid postulacionId,
        CancellationToken cancellationToken = default)
    {
        var resultado = await _consultarAdjudicabilidadHandler.HandleAsync(
            new ConsultarAdjudicabilidadPostulacionQuery(postulacionId),
            cancellationToken);

        return Ok(resultado);
    }

    [HttpGet("{postulacionId:guid}/titularidad")]
    [Authorize(Policy = PoliticasAutorizacionConsolidacion.ConsultaAdjudicabilidadInterna)]
    [ProducesResponseType(typeof(TitularidadPostulacionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<TitularidadPostulacionDto>> VerificarTitularidad(
        [FromRoute] Guid postulacionId,
        [FromQuery] Guid usuarioId,
        [FromQuery] Guid? postulanteId = null,
        CancellationToken cancellationToken = default)
    {
        var resultado = await _verificarTitularidadHandler.HandleAsync(
            new VerificarTitularidadPostulacionQuery(postulacionId, usuarioId, postulanteId),
            cancellationToken);

        return Ok(resultado);
    }
}
