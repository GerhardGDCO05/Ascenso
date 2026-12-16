using Ascenso.Programas.Api.Seguridad;
using Ascenso.Programas.Application.Universidades.Consultas.ConsultarUniversidadesActivasInterno;
using Ascenso.Programas.Application.Universidades.Consultas.ValidarUniversidadInterno;
using Ascenso.Programas.Application.Universidades.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Programas.Api.Controllers.internalv1;

/// <summary>
/// Contrato interno de solo lectura de universidades aliadas para <c>MS-POS</c>.
/// Exige el permiso <c>universidades:leer</c>.
/// </summary>
[ApiController]
[Route("internal/v1/universidades")]
[Authorize(Policy = PermisosUniversidad.Leer)]
public sealed class UniversidadesInternasController : ControllerBase
{
    private readonly ConsultarUniversidadesActivasInternoQueryHandler _consultarActivasHandler;
    private readonly ValidarUniversidadInternoQueryHandler _validarHandler;

    public UniversidadesInternasController(
        ConsultarUniversidadesActivasInternoQueryHandler consultarActivasHandler,
        ValidarUniversidadInternoQueryHandler validarHandler)
    {
        _consultarActivasHandler = consultarActivasHandler ?? throw new ArgumentNullException(nameof(consultarActivasHandler));
        _validarHandler = validarHandler ?? throw new ArgumentNullException(nameof(validarHandler));
    }

    [HttpGet("activas")]
    [ProducesResponseType(typeof(IReadOnlyList<UniversidadInternaCatalogoDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<UniversidadInternaCatalogoDto>>> ConsultarActivas(
        CancellationToken cancellationToken = default)
    {
        var resultado = await _consultarActivasHandler.HandleAsync(
            new ConsultarUniversidadesActivasInternoQuery(),
            cancellationToken);

        return Ok(resultado);
    }

    [HttpGet("{universidadAliadaId:guid}/validar")]
    [ProducesResponseType(typeof(UniversidadInternaCatalogoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UniversidadInternaCatalogoDto>> Validar(
        Guid universidadAliadaId,
        CancellationToken cancellationToken = default)
    {
        var resultado = await _validarHandler.HandleAsync(
            new ValidarUniversidadInternoQuery(universidadAliadaId),
            cancellationToken);

        return Ok(resultado);
    }
}
