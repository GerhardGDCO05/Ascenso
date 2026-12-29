using Ascenso.Becas.Api.Seguridad;
using Ascenso.Becas.Application.Otorgamiento.Puertos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Becas.Api.Controllers.v1;

[ApiController]
[Route("internal/v1/becas/periodos")]
[Authorize(Policy = PoliticasSeguridad.ServiceAccountInterno)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class UsoPeriodoInternoController(IConsultaUsoPeriodo consulta) : ControllerBase
{
    public sealed record UsoPeriodoDto(Guid PeriodoAcademicoId, bool EnUso);

    [HttpGet("{periodoAcademicoId:guid}/uso")]
    [ProducesResponseType(typeof(UsoPeriodoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<UsoPeriodoDto>> Obtener(Guid periodoAcademicoId, CancellationToken ct)
    {
        var clientes = User.Claims.Where(c => c.Type is "client_id" or "azp").ToArray();
        if (clientes.Length == 0 || clientes.Any(c => c.Value != "ms-plt-internal"))
            return Forbid();
        if (periodoAcademicoId == Guid.Empty)
            return BadRequest();

        return Ok(new UsoPeriodoDto(periodoAcademicoId, await consulta.EstaEnUsoAsync(periodoAcademicoId, ct)));
    }
}
