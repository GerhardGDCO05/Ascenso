using Ascenso.Plataforma.Api.Seguridad;
using Ascenso.Plataforma.Application.Calendario.Consultas.ObtenerPeriodoAcademicoActual;
using Ascenso.Plataforma.Application.Calendario.Consultas.ObtenerPeriodoAcademicoPorId;
using Ascenso.Plataforma.Application.Calendario.DTOs;
using Ascenso.Plataforma.Domain.Excepciones;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Plataforma.Api.Controllers.Internal.v1;

/// <summary>
/// Contratos internos de solo lectura de periodos académicos consumidos por MS-PRG, MS-POS y MS-BEC
/// (<c>docs/est_ndar_de_permisos_y_realm.md</c> §6).
/// </summary>
[ApiController]
[Route("internal/v1/periodos-academicos")]
[AllowAnonymous]
public sealed class PeriodosAcademicosInternosController : ControllerBase
{
    private readonly ObtenerPeriodoAcademicoPorIdQueryHandler _obtenerPorIdHandler;
    private readonly ObtenerPeriodoAcademicoActualQueryHandler _obtenerActualHandler;
    private readonly OpcionesSeguridadPlataforma _opcionesSeguridad;

    public PeriodosAcademicosInternosController(
        ObtenerPeriodoAcademicoPorIdQueryHandler obtenerPorIdHandler,
        ObtenerPeriodoAcademicoActualQueryHandler obtenerActualHandler,
        OpcionesSeguridadPlataforma opcionesSeguridad)
    {
        ArgumentNullException.ThrowIfNull(obtenerPorIdHandler);
        ArgumentNullException.ThrowIfNull(obtenerActualHandler);
        ArgumentNullException.ThrowIfNull(opcionesSeguridad);

        _obtenerPorIdHandler = obtenerPorIdHandler;
        _obtenerActualHandler = obtenerActualHandler;
        _opcionesSeguridad = opcionesSeguridad;
    }

    [HttpGet("actual")]
    [ProducesResponseType(typeof(PeriodoAcademicoInternoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PeriodoAcademicoInternoDto>> ObtenerActual(CancellationToken ct = default)
    {
        if (DebeRechazarSinAutenticacion())
        {
            return Unauthorized(CrearProblemaNoAutenticado());
        }

        var periodo = await _obtenerActualHandler.EjecutarInternoAsync(ct);
        return Ok(periodo);
    }

    [HttpGet("{periodoAcademicoId:guid}")]
    [ProducesResponseType(typeof(PeriodoAcademicoInternoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PeriodoAcademicoInternoDto>> ObtenerPorId(
        Guid periodoAcademicoId,
        CancellationToken ct = default)
    {
        if (DebeRechazarSinAutenticacion())
        {
            return Unauthorized(CrearProblemaNoAutenticado());
        }

        var periodo = await _obtenerPorIdHandler.EjecutarInternoAsync(
            new ObtenerPeriodoAcademicoPorIdQuery(periodoAcademicoId),
            ct);
        return Ok(periodo);
    }

    private bool DebeRechazarSinAutenticacion()
        => _opcionesSeguridad.ExigirAutenticacionContratosInternos
            && User.Identity?.IsAuthenticated != true;

    private ProblemDetails CrearProblemaNoAutenticado()
    {
        var problema = new ProblemDetails
        {
            Status = StatusCodes.Status401Unauthorized,
            Title = "No autenticado",
            Detail = "Se requiere un token de servicio válido para consumir contratos internos.",
            Instance = HttpContext.Request.Path
        };
        problema.Extensions["codigo"] = NoAutenticadoException.CodigoError;
        return problema;
    }
}
