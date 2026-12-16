using Ascenso.Plataforma.Api.Seguridad;
using Ascenso.Plataforma.Application.Rbac.Consultas.ListarPermisos;
using Ascenso.Plataforma.Application.Rbac.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Plataforma.Api.Controllers.v1;

[ApiController]
[Route("api/v1/permisos")]
[Authorize(Policy = PoliticasPermisosPlataforma.GestionRoles)]
[TypeFilter(typeof(FiltroSegundoFactorRequerido))]
public sealed class PermisosController : ControllerBase
{
    private readonly ListarPermisosQueryHandler _listarPermisosHandler;

    public PermisosController(ListarPermisosQueryHandler listarPermisosHandler)
    {
        ArgumentNullException.ThrowIfNull(listarPermisosHandler);
        _listarPermisosHandler = listarPermisosHandler;
    }

    /// <summary>
    /// Lista el catálogo oficial de permisos atómicos disponibles para asignar a roles.
    /// </summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<PermisoDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<PermisoDto>>> Listar(CancellationToken ct)
    {
        var permisos = await _listarPermisosHandler.EjecutarAsync(ct);
        return Ok(permisos);
    }
}
