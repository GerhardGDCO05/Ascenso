using Ascenso.Plataforma.Api.Seguridad;
using Ascenso.Plataforma.Application.Calendario.Consultas.ObtenerPeriodoAcademicoActual;
using Ascenso.Plataforma.Application.Calendario.Consultas.ObtenerPeriodoAcademicoPorId;
using Ascenso.Plataforma.Application.Calendario.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Plataforma.Api.Controllers.Internal.v1;

/// <summary>
/// Contratos internos de solo lectura de periodos académicos consumidos por MS-PRG, MS-POS y MS-BEC
/// (<c>docs/contratos/ms-plt/periodos-academicos.md</c> y <c>docs/est_ndar_de_permisos_y_realm.md</c> §6).
/// </summary>
[ApiController]
[Route("internal/v1/periodos-academicos")]
[Authorize(Policy = PoliticasPermisosPlataforma.ServicioInterno)]
public sealed class PeriodosAcademicosInternosController : ControllerBase
{
    private const string CodigoSolicitudInvalida = "SOLICITUD_INVALIDA";

    private readonly ObtenerPeriodoAcademicoPorIdQueryHandler _obtenerPorIdHandler;
    private readonly ObtenerPeriodoAcademicoActualQueryHandler _obtenerActualHandler;

    public PeriodosAcademicosInternosController(
        ObtenerPeriodoAcademicoPorIdQueryHandler obtenerPorIdHandler,
        ObtenerPeriodoAcademicoActualQueryHandler obtenerActualHandler)
    {
        ArgumentNullException.ThrowIfNull(obtenerPorIdHandler);
        ArgumentNullException.ThrowIfNull(obtenerActualHandler);

        _obtenerPorIdHandler = obtenerPorIdHandler;
        _obtenerActualHandler = obtenerActualHandler;
    }

    [HttpGet("actual")]
    [ProducesResponseType(typeof(PeriodoAcademicoInternoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PeriodoAcademicoInternoDto>> ObtenerActual(CancellationToken ct = default)
    {
        var periodo = await _obtenerActualHandler.EjecutarInternoAsync(ct);
        return Ok(periodo);
    }

    [HttpGet("{periodoAcademicoId:guid}")]
    [ProducesResponseType(typeof(PeriodoAcademicoInternoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PeriodoAcademicoInternoDto>> ObtenerPorId(
        Guid periodoAcademicoId,
        CancellationToken ct = default)
    {
        if (periodoAcademicoId == Guid.Empty)
        {
            var problema = new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Solicitud inválida",
                Detail = "El identificador del periodo académico no puede ser vacío.",
                Instance = HttpContext.Request.Path
            };
            problema.Extensions["codigo"] = CodigoSolicitudInvalida;

            return BadRequest(problema);
        }

        var periodo = await _obtenerPorIdHandler.EjecutarInternoAsync(
            new ObtenerPeriodoAcademicoPorIdQuery(periodoAcademicoId),
            ct);
        return Ok(periodo);
    }
}
