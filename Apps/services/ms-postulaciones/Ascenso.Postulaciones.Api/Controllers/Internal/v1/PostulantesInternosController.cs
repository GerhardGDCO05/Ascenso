using Ascenso.Postulaciones.Api.Seguridad;
using Ascenso.Postulaciones.Application.Postulantes.Consultas.ObtenerUsuarioDePostulante;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Postulaciones.Api.Controllers.Internal.v1;

/// <summary>
/// Consultas internas (S2S) sobre expedientes de postulantes. Usado por <c>MS-PLT</c> para RF-29 / RF-30.
/// </summary>
[ApiController]
[Route("internal/v1/postulantes")]
public sealed class PostulantesInternosController : ControllerBase
{
    private readonly ObtenerUsuarioDePostulanteQueryHandler _obtenerUsuarioHandler;

    public PostulantesInternosController(ObtenerUsuarioDePostulanteQueryHandler obtenerUsuarioHandler)
    {
        _obtenerUsuarioHandler = obtenerUsuarioHandler
            ?? throw new ArgumentNullException(nameof(obtenerUsuarioHandler));
    }

    /// <summary>
    /// Devuelve el usuario de identidad (<c>sub</c>) dueño del expediente del postulante.
    /// </summary>
    [HttpGet("{postulanteId:guid}/usuario")]
    [Authorize(Policy = PoliticasAutorizacionConsolidacion.ConsultaAdjudicabilidadInterna)]
    [ProducesResponseType(typeof(UsuarioDePostulanteDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UsuarioDePostulanteDto>> ObtenerUsuario(
        [FromRoute] Guid postulanteId,
        CancellationToken cancellationToken = default)
    {
        var resultado = await _obtenerUsuarioHandler.HandleAsync(
            new ObtenerUsuarioDePostulanteQuery(postulanteId),
            cancellationToken);

        return Ok(resultado);
    }
}
