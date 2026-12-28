using Ascenso.Plataforma.Api.Seguridad;
using Ascenso.Plataforma.Application.Comunicaciones.Comandos.ConfigurarRecordatoriosComite;
using Ascenso.Plataforma.Application.Comunicaciones.Consultas.ObtenerConfiguracionRecordatoriosComite;
using Ascenso.Plataforma.Application.Comunicaciones.DTOs;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Ascenso.Plataforma.Api.Controllers.v1;

[ApiController]
[Route("api/v1/programas/{programaBecaId:guid}/configuracion-recordatorios")]
[Authorize(Policy = PoliticasPermisosPlataforma.AtencionPostulaciones)]
[TypeFilter(typeof(FiltroSegundoFactorRequerido))]
public sealed class ConfiguracionRecordatoriosController : ControllerBase
{
    private readonly ObtenerConfiguracionRecordatoriosComiteQueryHandler _obtenerHandler;
    private readonly ConfigurarRecordatoriosComiteCommandHandler _configurarHandler;

    public ConfiguracionRecordatoriosController(
        ObtenerConfiguracionRecordatoriosComiteQueryHandler obtenerHandler,
        ConfigurarRecordatoriosComiteCommandHandler configurarHandler)
    {
        ArgumentNullException.ThrowIfNull(obtenerHandler);
        ArgumentNullException.ThrowIfNull(configurarHandler);

        _obtenerHandler = obtenerHandler;
        _configurarHandler = configurarHandler;
    }

    /// <summary>
    /// Consulta la configuración efectiva de días de anticipación para recordatorios del comité evaluador.
    /// </summary>
    [HttpGet("evaluacion-comite")]
    [ProducesResponseType<ConfiguracionRecordatorioDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<ConfiguracionRecordatorioDto>> ObtenerEvaluacionComite(
        Guid programaBecaId,
        CancellationToken ct)
    {
        var configuracion = await _obtenerHandler.EjecutarAsync(
            new ObtenerConfiguracionRecordatoriosComiteQuery(programaBecaId),
            ct);

        return Ok(configuracion);
    }

    /// <summary>
    /// Define o actualiza los días de anticipación (entre 1 y 30, sin duplicados) y estado activo
    /// de los recordatorios preventivos del comité evaluador para el programa indicado.
    /// </summary>
    [HttpPut("evaluacion-comite")]
    [ProducesResponseType<ConfiguracionRecordatorioDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ConfiguracionRecordatorioDto>> ConfigurarEvaluacionComite(
        Guid programaBecaId,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] ConfigurarRecordatoriosComiteRequest? request,
        CancellationToken ct)
    {
        var comando = new ConfigurarRecordatoriosComiteCommand(
            programaBecaId,
            request?.DiasAnticipacion,
            request?.Activo);

        var resultado = await _configurarHandler.EjecutarAsync(comando, ct);
        return Ok(resultado);
    }

    /// <summary>
    /// Lista la configuración efectiva (propia o por defecto) de todos los tipos de plazo con recordatorio
    /// del programa: comité evaluador (RF-31) y plazos del postulante y becario (RF-30).
    /// </summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<ConfiguracionRecordatorioDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<ConfiguracionRecordatorioDto>>> Listar(
        Guid programaBecaId,
        CancellationToken ct)
    {
        var resultado = new List<ConfiguracionRecordatorioDto>(RutasTipoPlazo.Count);
        foreach (var tipo in RutasTipoPlazo.Values)
        {
            resultado.Add(await _obtenerHandler.EjecutarAsync(
                new ObtenerConfiguracionRecordatoriosComiteQuery(programaBecaId, tipo),
                ct));
        }

        return Ok(resultado);
    }

    /// <summary>
    /// Consulta la configuración de recordatorios de un plazo del postulante o becario (RF-30 / HU-30A):
    /// <c>subsanacion-documental</c>, <c>aceptacion-oferta</c>, <c>entrega-reporte-academico</c>,
    /// <c>solicitud-renovacion</c> o <c>revision-suspension</c>. Sin configuración propia se aplican 7 y 2 días de anticipación.
    /// </summary>
    [HttpGet("{tipoPlazo}")]
    [ProducesResponseType<ConfiguracionRecordatorioDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ConfiguracionRecordatorioDto>> ObtenerPorTipo(
        Guid programaBecaId,
        string tipoPlazo,
        CancellationToken ct)
    {
        if (!RutasTipoPlazo.TryGetValue(tipoPlazo, out var tipo))
        {
            return TipoPlazoNoEncontrado(tipoPlazo);
        }

        return Ok(await _obtenerHandler.EjecutarAsync(
            new ObtenerConfiguracionRecordatoriosComiteQuery(programaBecaId, tipo),
            ct));
    }

    /// <summary>
    /// Define los días de anticipación (1 a 30, sin duplicados) y el estado activo de los recordatorios
    /// de un plazo del postulante o becario para el programa (RF-30 / HU-30A). Requiere segundo factor.
    /// </summary>
    [HttpPut("{tipoPlazo}")]
    [ProducesResponseType<ConfiguracionRecordatorioDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ConfiguracionRecordatorioDto>> ConfigurarPorTipo(
        Guid programaBecaId,
        string tipoPlazo,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] ConfigurarRecordatoriosComiteRequest? request,
        CancellationToken ct)
    {
        if (!RutasTipoPlazo.TryGetValue(tipoPlazo, out var tipo))
        {
            return TipoPlazoNoEncontrado(tipoPlazo);
        }

        return Ok(await _configurarHandler.EjecutarAsync(
            new ConfigurarRecordatoriosComiteCommand(
                programaBecaId,
                request?.DiasAnticipacion,
                request?.Activo,
                tipo),
            ct));
    }

    /// <summary>Segmento de ruta de cada tipo de plazo con recordatorio configurable.</summary>
    public static readonly IReadOnlyDictionary<string, TipoPlazoVencimiento> RutasTipoPlazo =
        new Dictionary<string, TipoPlazoVencimiento>(StringComparer.OrdinalIgnoreCase)
        {
            ["evaluacion-comite"] = TipoPlazoVencimiento.EvaluacionComite,
            ["subsanacion-documental"] = TipoPlazoVencimiento.SubsanacionDocumental,
            ["aceptacion-oferta"] = TipoPlazoVencimiento.AceptacionOferta,
            ["entrega-reporte-academico"] = TipoPlazoVencimiento.EntregaReporteAcademico,
            ["solicitud-renovacion"] = TipoPlazoVencimiento.SolicitudRenovacion,
            ["revision-suspension"] = TipoPlazoVencimiento.RevisionSuspension
        };

    private NotFoundObjectResult TipoPlazoNoEncontrado(string tipoPlazo) =>
        NotFound(new ProblemDetails
        {
            Status = StatusCodes.Status404NotFound,
            Title = "Tipo de plazo no encontrado",
            Detail = $"'{tipoPlazo}' no es un tipo de plazo con recordatorios configurables.",
            Extensions = { ["codigo"] = "TIPO_PLAZO_NO_ENCONTRADO" }
        });
}

public sealed record ConfigurarRecordatoriosComiteRequest(
    IReadOnlyList<int>? DiasAnticipacion = null,
    bool? Activo = null);
