using Ascenso.Plataforma.Api.Seguridad;
using Ascenso.Plataforma.Application.Rbac.Comandos.ActualizarRol;
using Ascenso.Plataforma.Application.Rbac.Comandos.CrearRol;
using Ascenso.Plataforma.Application.Rbac.Comandos.EliminarRol;
using Ascenso.Plataforma.Application.Rbac.Consultas.ListarRoles;
using Ascenso.Plataforma.Application.Rbac.Consultas.ObtenerRol;
using Ascenso.Plataforma.Application.Rbac.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Plataforma.Api.Controllers.v1;

[ApiController]
[Route("api/v1/roles")]
[Authorize]
[TypeFilter(typeof(FiltroSegundoFactorRequerido))]
public sealed class RolesController : ControllerBase
{
    private readonly ListarRolesQueryHandler _listarRolesHandler;
    private readonly ObtenerRolQueryHandler _obtenerRolHandler;
    private readonly CrearRolCommandHandler _crearRolHandler;
    private readonly ActualizarRolCommandHandler _actualizarRolHandler;
    private readonly EliminarRolCommandHandler _eliminarRolHandler;

    public RolesController(
        ListarRolesQueryHandler listarRolesHandler,
        ObtenerRolQueryHandler obtenerRolHandler,
        CrearRolCommandHandler crearRolHandler,
        ActualizarRolCommandHandler actualizarRolHandler,
        EliminarRolCommandHandler eliminarRolHandler)
    {
        ArgumentNullException.ThrowIfNull(listarRolesHandler);
        ArgumentNullException.ThrowIfNull(obtenerRolHandler);
        ArgumentNullException.ThrowIfNull(crearRolHandler);
        ArgumentNullException.ThrowIfNull(actualizarRolHandler);
        ArgumentNullException.ThrowIfNull(eliminarRolHandler);

        _listarRolesHandler = listarRolesHandler;
        _obtenerRolHandler = obtenerRolHandler;
        _crearRolHandler = crearRolHandler;
        _actualizarRolHandler = actualizarRolHandler;
        _eliminarRolHandler = eliminarRolHandler;
    }

    /// <summary>
    /// Lista todos los roles base del sistema y roles personalizados registrados.
    /// </summary>
    [HttpGet]
    [Authorize(Policy = PoliticasPermisosPlataforma.LecturaRoles)]
    [ProducesResponseType<IReadOnlyList<RolResumenDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<RolResumenDto>>> Listar(CancellationToken ct)
    {
        var roles = await _listarRolesHandler.EjecutarAsync(ct);
        return Ok(roles);
    }

    /// <summary>
    /// Obtiene el detalle completo de un rol junto con sus permisos atómicos asignados.
    /// </summary>
    [HttpGet("{rolId:guid}")]
    [Authorize(Policy = PoliticasPermisosPlataforma.GestionRoles)]
    [ProducesResponseType<RolDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RolDto>> ObtenerPorId(Guid rolId, CancellationToken ct)
    {
        var rol = await _obtenerRolHandler.EjecutarAsync(new ObtenerRolQuery(rolId), ct);
        return Ok(rol);
    }

    /// <summary>
    /// Crea un nuevo rol interno personalizado con permisos atómicos del catálogo oficial.
    /// </summary>
    [HttpPost]
    [Authorize(Policy = PoliticasPermisosPlataforma.GestionRoles)]
    [ProducesResponseType<RolDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<RolDto>> Crear(
        [FromBody] CrearRolRequest request,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);

        var comando = new CrearRolCommand(
            request.Codigo,
            request.Nombre,
            request.Descripcion,
            request.Exige2FA,
            request.PermisosCodigos);

        var creado = await _crearRolHandler.EjecutarAsync(comando, ct);
        return CreatedAtAction(nameof(ObtenerPorId), new { rolId = creado.Id }, creado);
    }

    /// <summary>
    /// Actualiza la configuración y matriz de permisos atómicos de un rol existente.
    /// </summary>
    [HttpPut("{rolId:guid}")]
    [Authorize(Policy = PoliticasPermisosPlataforma.GestionRoles)]
    [ProducesResponseType<RolDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<RolDto>> Actualizar(
        Guid rolId,
        [FromBody] ActualizarRolRequest request,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);

        var comando = new ActualizarRolCommand(
            rolId,
            request.Nombre,
            request.Descripcion,
            request.Exige2FA,
            request.PermisosCodigos,
            request.VersionEsperada);

        var actualizado = await _actualizarRolHandler.EjecutarAsync(comando, ct);
        return Ok(actualizado);
    }

    /// <summary>
    /// Elimina un rol personalizado (los roles base del sistema están protegidos).
    /// </summary>
    [HttpDelete("{rolId:guid}")]
    [Authorize(Policy = PoliticasPermisosPlataforma.GestionRoles)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Eliminar(
        Guid rolId,
        [FromQuery] int? versionEsperada = null,
        CancellationToken ct = default)
    {
        await _eliminarRolHandler.EjecutarAsync(new EliminarRolCommand(rolId, versionEsperada), ct);
        return NoContent();
    }
}

public sealed record CrearRolRequest(
    string? Codigo,
    string Nombre,
    string? Descripcion,
    bool Exige2FA,
    IReadOnlyCollection<string> PermisosCodigos);

public sealed record ActualizarRolRequest(
    string Nombre,
    string? Descripcion,
    bool Exige2FA,
    IReadOnlyCollection<string> PermisosCodigos,
    int? VersionEsperada = null);
