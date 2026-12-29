using Ascenso.Programas.Api.Seguridad;
using Ascenso.Programas.Application.Programas.Abstracciones;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Programas.Api.Controllers.internalv1;

[ApiController]
[Route("internal/v1/programas/periodos")]
[Authorize(Policy = PermisosPrograma.Leer)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class UsoPeriodoInternoController(IProgramaInternoReader programas) : ControllerBase
{
    public sealed record UsoPeriodoDto(Guid PeriodoAcademicoId, bool EnUso);

    [HttpGet("{periodoAcademicoId:guid}/uso")]
    [ProducesResponseType(typeof(UsoPeriodoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<UsoPeriodoDto>> Obtener(
        Guid periodoAcademicoId, [FromQuery] string codigo, CancellationToken ct)
    {
        var clientes = User.Claims.Where(c => c.Type is "client_id" or "azp").ToArray();
        if (clientes.Length == 0 || clientes.Any(c => c.Value != "ms-plt-internal")
            || !User.HasClaim("aud", "ascenso-api"))
            return Forbid();
        if (periodoAcademicoId == Guid.Empty || string.IsNullOrWhiteSpace(codigo) || codigo.Length > 32)
            return BadRequest();

        var enUso = await programas.PeriodoEnUsoAsync(periodoAcademicoId, codigo, ct);
        return Ok(new UsoPeriodoDto(periodoAcademicoId, enUso));
    }
}
