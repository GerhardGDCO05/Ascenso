using Ascenso.Programas.Api.Seguridad;
using Ascenso.Programas.Application.Convocatorias.Abstracciones;
using Ascenso.Programas.Application.Programas.Abstracciones;
using Ascenso.Programas.Application.Programas.Consultas.ObtenerCuentaInstitucionalInterna;
using Ascenso.Programas.Application.Programas.DTOs;
using Ascenso.Programas.Infrastructure.Adapters.Consultas;
using Ascenso.Programas.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Programas.Api.Controllers.internalv1;

/// <summary>Consulta de solo lectura para desembolsos institucionales de MS-BEC.</summary>
[ApiController]
[Route("internal/v1/programas")]
[Authorize(Policy = PermisosPrograma.Leer)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CuentaInstitucionalInternaController(
    IProgramaInternoReader programas, ProgramasDbContext contexto, IRelojConvocatorias reloj) : ControllerBase
{
    private readonly ObtenerCuentaInstitucionalInternaQueryHandler _handler =
        new(programas, new MatriculaInstitucionalReader(contexto), reloj);

    [HttpGet("{programaBecaId:guid}/periodos/{periodoAcademicoId:guid}/cuenta-institucional")]
    [ProducesResponseType(typeof(CuentaInstitucionalInternaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CuentaInstitucionalInternaDto>> Obtener(
        Guid programaBecaId, Guid periodoAcademicoId, [FromQuery] Guid costoMatriculaReferenciaId,
        CancellationToken cancellationToken)
    {
        var clientes = User.Claims.Where(claim => claim.Type is "client_id" or "azp").ToArray();
        if (clientes.Length == 0 || clientes.Any(claim => claim.Value != "ms-bec-internal")
            || !User.HasClaim("aud", "ascenso-api"))
        {
            return Forbid();
        }

        return Ok(await _handler.HandleAsync(new ObtenerCuentaInstitucionalInternaQuery(
            programaBecaId, periodoAcademicoId, costoMatriculaReferenciaId), cancellationToken));
    }
}
