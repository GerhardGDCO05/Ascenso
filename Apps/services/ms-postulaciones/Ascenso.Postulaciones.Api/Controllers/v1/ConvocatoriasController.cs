using Ascenso.Postulaciones.Application.Convocatorias.Consultas.ConsultarConvocatoriasAbiertas;
using Ascenso.Postulaciones.Application.Convocatorias.Consultas.ObtenerConvocatoriaPublica;
using Ascenso.Postulaciones.Application.Convocatorias.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Postulaciones.Api.Controllers.v1;

[ApiController]
[Authorize]
[Route("api/v1/convocatorias")]
public sealed class ConvocatoriasController : ControllerBase
{
    private readonly ConsultarConvocatoriasAbiertasQueryHandler _consultarAbiertasHandler;
    private readonly ObtenerConvocatoriaPublicaQueryHandler _obtenerPublicaHandler;

    public ConvocatoriasController(
        ConsultarConvocatoriasAbiertasQueryHandler consultarAbiertasHandler,
        ObtenerConvocatoriaPublicaQueryHandler obtenerPublicaHandler)
    {
        _consultarAbiertasHandler = consultarAbiertasHandler
            ?? throw new ArgumentNullException(nameof(consultarAbiertasHandler));
        _obtenerPublicaHandler = obtenerPublicaHandler
            ?? throw new ArgumentNullException(nameof(obtenerPublicaHandler));
    }

    [HttpGet("abiertas")]
    [ProducesResponseType(typeof(IReadOnlyList<ConvocatoriaAbiertaDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<IReadOnlyList<ConvocatoriaAbiertaDto>>> ConsultarAbiertas(
        CancellationToken cancellationToken = default)
    {
        var resultado = await _consultarAbiertasHandler.HandleAsync(
            new ConsultarConvocatoriasAbiertasQuery(),
            cancellationToken);

        return Ok(resultado);
    }

    [HttpGet("{convocatoriaId:guid}")]
    [ProducesResponseType(typeof(ConvocatoriaPublicaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<ConvocatoriaPublicaDto>> ObtenerPorId(
        Guid convocatoriaId,
        CancellationToken cancellationToken = default)
    {
        var resultado = await _obtenerPublicaHandler.HandleAsync(
            new ObtenerConvocatoriaPublicaQuery(convocatoriaId),
            cancellationToken);

        return Ok(resultado);
    }
}
