using Ascenso.Plataforma.Api.Seguridad;
using Ascenso.Plataforma.Application.Calendario.Comandos.ActivarPeriodoAcademico;
using Ascenso.Plataforma.Application.Calendario.Comandos.ActualizarPeriodoAcademico;
using Ascenso.Plataforma.Application.Calendario.Comandos.CrearPeriodoAcademico;
using Ascenso.Plataforma.Application.Calendario.Comandos.EliminarPeriodoAcademico;
using Ascenso.Plataforma.Application.Calendario.Consultas.ListarPeriodosAcademicos;
using Ascenso.Plataforma.Application.Calendario.Consultas.ObtenerEstadoActivacionCalendario;
using Ascenso.Plataforma.Application.Calendario.Consultas.ObtenerPeriodoAcademicoActual;
using Ascenso.Plataforma.Application.Calendario.Consultas.ObtenerPeriodoAcademicoPorId;
using Ascenso.Plataforma.Application.Calendario.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Plataforma.Api.Controllers.v1;

[ApiController]
[Route("api/v1/periodos-academicos")]
[Authorize]
public sealed class PeriodosAcademicosController : ControllerBase
{
    private readonly ListarPeriodosAcademicosQueryHandler _listarHandler;
    private readonly ObtenerPeriodoAcademicoPorIdQueryHandler _obtenerPorIdHandler;
    private readonly ObtenerPeriodoAcademicoActualQueryHandler _obtenerActualHandler;
    private readonly ObtenerEstadoActivacionCalendarioQueryHandler _obtenerEstadoActivacionHandler;
    private readonly CrearPeriodoAcademicoCommandHandler _crearHandler;
    private readonly ActualizarPeriodoAcademicoCommandHandler _actualizarHandler;
    private readonly ActivarPeriodoAcademicoCommandHandler _activarHandler;
    private readonly EliminarPeriodoAcademicoCommandHandler _eliminarHandler;

    public PeriodosAcademicosController(
        ListarPeriodosAcademicosQueryHandler listarHandler,
        ObtenerPeriodoAcademicoPorIdQueryHandler obtenerPorIdHandler,
        ObtenerPeriodoAcademicoActualQueryHandler obtenerActualHandler,
        ObtenerEstadoActivacionCalendarioQueryHandler obtenerEstadoActivacionHandler,
        CrearPeriodoAcademicoCommandHandler crearHandler,
        ActualizarPeriodoAcademicoCommandHandler actualizarHandler,
        ActivarPeriodoAcademicoCommandHandler activarHandler,
        EliminarPeriodoAcademicoCommandHandler eliminarHandler)
    {
        ArgumentNullException.ThrowIfNull(listarHandler);
        ArgumentNullException.ThrowIfNull(obtenerPorIdHandler);
        ArgumentNullException.ThrowIfNull(obtenerActualHandler);
        ArgumentNullException.ThrowIfNull(obtenerEstadoActivacionHandler);
        ArgumentNullException.ThrowIfNull(crearHandler);
        ArgumentNullException.ThrowIfNull(actualizarHandler);
        ArgumentNullException.ThrowIfNull(activarHandler);
        ArgumentNullException.ThrowIfNull(eliminarHandler);

        _listarHandler = listarHandler;
        _obtenerPorIdHandler = obtenerPorIdHandler;
        _obtenerActualHandler = obtenerActualHandler;
        _obtenerEstadoActivacionHandler = obtenerEstadoActivacionHandler;
        _crearHandler = crearHandler;
        _actualizarHandler = actualizarHandler;
        _activarHandler = activarHandler;
        _eliminarHandler = eliminarHandler;
    }

    /// <summary>
    /// Lista todos los periodos académicos ordenados por <c>ordenSecuencia</c> ascendente (filtro opcional por estado).
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<PeriodoAcademicoDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IReadOnlyList<PeriodoAcademicoDto>>> Listar(
        [FromQuery] string? estado = null,
        CancellationToken ct = default)
    {
        var periodos = await _listarHandler.EjecutarAsync(new ListarPeriodosAcademicosQuery(estado), ct);
        return Ok(periodos);
    }

    /// <summary>
    /// Obtiene el periodo académico actualmente vigente (<c>esActual = true</c>).
    /// </summary>
    [HttpGet("actual")]
    [ProducesResponseType(typeof(PeriodoAcademicoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PeriodoAcademicoDto>> ObtenerActual(CancellationToken ct = default)
    {
        var periodo = await _obtenerActualHandler.EjecutarAsync(ct);
        return Ok(periodo);
    }

    /// <summary>
    /// Consulta el estado de activación del calendario y alerta preventiva sin mutar el periodo vigente.
    /// </summary>
    [HttpGet("estado-activacion")]
    [Authorize(Policy = PoliticasPermisosPlataforma.ActivacionPeriodoCalendario)]
    [TypeFilter(typeof(FiltroSegundoFactorRequerido))]
    [ProducesResponseType(typeof(EstadoActivacionCalendarioDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<EstadoActivacionCalendarioDto>> ObtenerEstadoActivacion(
        CancellationToken ct = default)
    {
        var estado = await _obtenerEstadoActivacionHandler.EjecutarAsync(
            new ObtenerEstadoActivacionCalendarioQuery(),
            ct);
        return Ok(estado);
    }

    /// <summary>
    /// Obtiene un periodo académico por su identificador único.
    /// </summary>
    [HttpGet("{periodoAcademicoId:guid}")]
    [ProducesResponseType(typeof(PeriodoAcademicoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PeriodoAcademicoDto>> ObtenerPorId(
        Guid periodoAcademicoId,
        CancellationToken ct = default)
    {
        var periodo = await _obtenerPorIdHandler.EjecutarAsync(
            new ObtenerPeriodoAcademicoPorIdQuery(periodoAcademicoId),
            ct);
        return Ok(periodo);
    }

    /// <summary>
    /// Crea un nuevo periodo académico en estado PROGRAMADO permitiendo solapamiento de fechas.
    /// </summary>
    [HttpPost]
    [Authorize(Policy = PoliticasPermisosPlataforma.GestionCalendario)]
    [TypeFilter(typeof(FiltroSegundoFactorRequerido))]
    [ProducesResponseType(typeof(PeriodoAcademicoDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PeriodoAcademicoDto>> Crear(
        [FromBody] CrearPeriodoAcademicoRequest request,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var creado = await _crearHandler.EjecutarAsync(
            new CrearPeriodoAcademicoCommand(
                request.Codigo,
                request.Nombre,
                request.OrdenSecuencia,
                request.FechaInicio,
                request.FechaFin),
            ct);

        return CreatedAtAction(
            nameof(ObtenerPorId),
            new { periodoAcademicoId = creado.Id },
            creado);
    }

    /// <summary>
    /// Actualiza un periodo académico respetando la mutabilidad por estado y control optimista de versión.
    /// </summary>
    [HttpPut("{periodoAcademicoId:guid}")]
    [Authorize(Policy = PoliticasPermisosPlataforma.GestionCalendario)]
    [TypeFilter(typeof(FiltroSegundoFactorRequerido))]
    [ProducesResponseType(typeof(PeriodoAcademicoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PeriodoAcademicoDto>> Actualizar(
        Guid periodoAcademicoId,
        [FromBody] ActualizarPeriodoAcademicoRequest request,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var actualizado = await _actualizarHandler.EjecutarAsync(
            new ActualizarPeriodoAcademicoCommand(
                periodoAcademicoId,
                request.Codigo,
                request.Nombre,
                request.OrdenSecuencia,
                request.FechaInicio,
                request.FechaFin,
                request.Motivo,
                request.Version),
            ct);

        return Ok(actualizado);
    }

    /// <summary>
    /// Activa manualmente el siguiente periodo académico PROGRAMADO cerrando atómicamente el periodo vigente saliente.
    /// </summary>
    [HttpPost("{periodoAcademicoId:guid}/activar")]
    [Authorize(Policy = PoliticasPermisosPlataforma.ActivacionPeriodoCalendario)]
    [TypeFilter(typeof(FiltroSegundoFactorRequerido))]
    [ProducesResponseType(typeof(ResultadoActivacionPeriodoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ResultadoActivacionPeriodoDto>> Activar(
        Guid periodoAcademicoId,
        [FromBody] ActivarPeriodoAcademicoRequest request,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var resultado = await _activarHandler.EjecutarAsync(
            new ActivarPeriodoAcademicoCommand(
                periodoAcademicoId,
                request.ConfirmacionExplicita,
                request.VersionEntrante,
                request.VersionSaliente),
            ct);

        return Ok(resultado);
    }

    /// <summary>
    /// Elimina físicamente un periodo académico PROGRAMADO sin registros asociados en el ecosistema.
    /// </summary>
    [HttpDelete("{periodoAcademicoId:guid}")]
    [Authorize(Policy = PoliticasPermisosPlataforma.GestionCalendario)]
    [TypeFilter(typeof(FiltroSegundoFactorRequerido))]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Eliminar(
        Guid periodoAcademicoId,
        [FromQuery] int? versionEsperada = null,
        CancellationToken ct = default)
    {
        await _eliminarHandler.EjecutarAsync(
            new EliminarPeriodoAcademicoCommand(periodoAcademicoId, versionEsperada),
            ct);

        return NoContent();
    }
}

public sealed record class CrearPeriodoAcademicoRequest(
    string Codigo,
    string Nombre,
    int OrdenSecuencia,
    DateOnly FechaInicio,
    DateOnly FechaFin);

public sealed record class ActualizarPeriodoAcademicoRequest(
    string Codigo,
    string Nombre,
    int OrdenSecuencia,
    DateOnly FechaInicio,
    DateOnly FechaFin,
    string? Motivo,
    int Version);

public sealed record class ActivarPeriodoAcademicoRequest(
    bool ConfirmacionExplicita,
    int VersionEntrante,
    int? VersionSaliente);
