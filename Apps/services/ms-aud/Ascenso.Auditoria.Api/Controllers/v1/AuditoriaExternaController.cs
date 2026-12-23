using Ascenso.Auditoria.Api.Seguridad;
using Ascenso.Auditoria.Application.AuditoriaExterna.Comandos;
using Ascenso.Auditoria.Application.AuditoriaExterna.Consultas;
using Ascenso.Auditoria.Domain.AuditoriaExterna.Agregados;
using Ascenso.Auditoria.Domain.Reportes.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Auditoria.Api.Controllers.v1;

/// <summary>
/// Parámetros de exportación para auditorías externas (RF-36, HU-36A). Exige el permiso
/// <c>auditoria:exportar_externa</c> y segundo factor completado en Keycloak.
/// </summary>
[ApiController]
[Route("api/v1/auditoria-externa/plantillas")]
[Authorize(Policy = PermisosAuditoriaExterna.Exportar)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public sealed class AuditoriaExternaController : ControllerBase
{
    private const string FormatoInvalido = "FORMATO_EXPORTACION_INVALIDO";

    private readonly PlantillasExportacionCommandHandler _comandos;
    private readonly PlantillasExportacionQueryHandler _consultas;

    public AuditoriaExternaController(PlantillasExportacionCommandHandler comandos, PlantillasExportacionQueryHandler consultas)
    {
        _comandos = comandos ?? throw new ArgumentNullException(nameof(comandos));
        _consultas = consultas ?? throw new ArgumentNullException(nameof(consultas));
    }

    /// <summary>Plantillas de exportación; con <c>incluirInactivas=true</c> también las retiradas.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<PlantillaExportacionDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PlantillaExportacionDto>>> Listar(
        [FromQuery] bool incluirInactivas = false,
        CancellationToken cancellationToken = default)
        => Ok(await _consultas.HandleAsync(new ListarPlantillasExportacionQuery(!incluirInactivas), cancellationToken));

    [HttpGet("{plantillaId:guid}")]
    [ProducesResponseType(typeof(PlantillaExportacionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PlantillaExportacionDto>> Obtener(Guid plantillaId, CancellationToken cancellationToken = default)
        => Ok(await _consultas.HandleAsync(new ObtenerPlantillaExportacionQuery(plantillaId), cancellationToken));

    /// <summary>Crea una plantilla con los periodos, filtros, contenidos y formato del paquete.</summary>
    [HttpPost]
    [ProducesResponseType(typeof(PlantillaExportacionDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PlantillaExportacionDto>> Crear(
        [FromBody] PlantillaExportacionRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!TryParametros(request, out var parametros, out var problema))
        {
            return problema!;
        }

        if (!TryUsuario(out var usuarioId))
        {
            return Forbid();
        }

        var creada = await _comandos.HandleAsync(new CrearPlantillaExportacionCommand(parametros!, usuarioId), cancellationToken);
        return CreatedAtAction(nameof(Obtener), new { plantillaId = creada.Id }, creada);
    }

    /// <summary>Reemplaza los parámetros de una plantilla activa.</summary>
    [HttpPut("{plantillaId:guid}")]
    [ProducesResponseType(typeof(PlantillaExportacionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PlantillaExportacionDto>> Actualizar(
        Guid plantillaId,
        [FromBody] PlantillaExportacionRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!TryParametros(request, out var parametros, out var problema))
        {
            return problema!;
        }

        if (!TryUsuario(out var usuarioId))
        {
            return Forbid();
        }

        return Ok(await _comandos.HandleAsync(new ActualizarPlantillaExportacionCommand(plantillaId, parametros!, usuarioId), cancellationToken));
    }

    /// <summary>Desactiva la plantilla; se conserva para la trazabilidad de los paquetes generados.</summary>
    [HttpPost("{plantillaId:guid}/desactivacion")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Desactivar(Guid plantillaId, CancellationToken cancellationToken = default)
    {
        if (!TryUsuario(out var usuarioId))
        {
            return Forbid();
        }

        await _comandos.HandleAsync(new DesactivarPlantillaExportacionCommand(plantillaId, usuarioId), cancellationToken);
        return NoContent();
    }

    private bool TryUsuario(out Guid usuarioId)
        => Guid.TryParse(User.FindFirst(PoliticasHistorial.ClaimUsuario)?.Value, out usuarioId);

    private bool TryParametros(PlantillaExportacionRequest request, out ParametrosExportacion? parametros, out ObjectResult? problema)
    {
        parametros = null;
        problema = null;
        if (!CodigoFormatoExportacion.TryDesdeCodigo(request.FormatoPreferido, out var formato))
        {
            problema = Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: FormatoInvalido,
                detail: "El formato preferido debe ser PDF o XLSX.",
                extensions: new Dictionary<string, object?> { ["codigo"] = FormatoInvalido });
            return false;
        }

        parametros = new ParametrosExportacion(
            request.NombrePlantilla,
            request.PeriodosAcademicosIds,
            request.ProgramasIds,
            request.DonantesIds,
            request.UniversidadesIds,
            request.IncluirResumenFondosDesembolsados,
            request.IncluirNominasBecarios,
            request.IncluirRespaldosContables,
            formato);
        return true;
    }
}

/// <summary>
/// Cuerpo para crear o actualizar una plantilla de exportación.
/// </summary>
public sealed record PlantillaExportacionRequest(
    string? NombrePlantilla,
    IReadOnlyList<Guid>? PeriodosAcademicosIds,
    IReadOnlyList<Guid>? ProgramasIds,
    IReadOnlyList<Guid>? DonantesIds,
    IReadOnlyList<Guid>? UniversidadesIds,
    bool IncluirResumenFondosDesembolsados,
    bool IncluirNominasBecarios,
    bool IncluirRespaldosContables,
    string? FormatoPreferido);
