using Ascenso.Postulaciones.Application.Borradores.Comandos.IniciarORetomarBorrador;
using Ascenso.Postulaciones.Application.Borradores.Consultas.ListarMisBorradores;
using Ascenso.Postulaciones.Application.Borradores.Consultas.ObtenerMiBorrador;
using Ascenso.Postulaciones.Application.Borradores.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Postulaciones.Api.Controllers.v1;

public sealed record IniciarORetomarBorradorRequest(Guid ConvocatoriaId);

[ApiController]
[Authorize]
[Route("api/v1/borradores-postulacion")]
public sealed class BorradoresPostulacionController : ControllerBase
{
    private readonly IniciarORetomarBorradorCommandHandler _iniciarHandler;
    private readonly ListarMisBorradoresQueryHandler _listarMiosHandler;
    private readonly ObtenerMiBorradorQueryHandler _obtenerMioHandler;

    public BorradoresPostulacionController(
        IniciarORetomarBorradorCommandHandler iniciarHandler,
        ListarMisBorradoresQueryHandler listarMiosHandler,
        ObtenerMiBorradorQueryHandler obtenerMioHandler)
    {
        _iniciarHandler = iniciarHandler
            ?? throw new ArgumentNullException(nameof(iniciarHandler));
        _listarMiosHandler = listarMiosHandler
            ?? throw new ArgumentNullException(nameof(listarMiosHandler));
        _obtenerMioHandler = obtenerMioHandler
            ?? throw new ArgumentNullException(nameof(obtenerMioHandler));
    }

    [HttpPost]
    [ProducesResponseType(typeof(BorradorPostulacionDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(BorradorPostulacionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<BorradorPostulacionDto>> IniciarORetomar(
        [FromBody] IniciarORetomarBorradorRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var resultado = await _iniciarHandler.HandleAsync(
            new IniciarORetomarBorradorCommand(request.ConvocatoriaId),
            cancellationToken);

        if (resultado.EsNuevo)
        {
            return CreatedAtAction(
                nameof(ObtenerPorId),
                new { borradorId = resultado.Borrador.Id },
                resultado.Borrador);
        }

        return Ok(resultado.Borrador);
    }

    [HttpGet("mios")]
    [ProducesResponseType(typeof(IReadOnlyList<BorradorPostulacionResumenDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IReadOnlyList<BorradorPostulacionResumenDto>>> ListarMios(
        CancellationToken cancellationToken = default)
    {
        var resultado = await _listarMiosHandler.HandleAsync(
            new ListarMisBorradoresQuery(),
            cancellationToken);

        return Ok(resultado);
    }

    [HttpGet("{borradorId:guid}")]
    [ProducesResponseType(typeof(BorradorPostulacionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<BorradorPostulacionDto>> ObtenerPorId(
        Guid borradorId,
        CancellationToken cancellationToken = default)
    {
        var resultado = await _obtenerMioHandler.HandleAsync(
            new ObtenerMiBorradorQuery(borradorId),
            cancellationToken);

        return Ok(resultado);
    }
}
