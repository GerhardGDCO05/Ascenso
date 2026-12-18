using Ascenso.Plataforma.Api.Seguridad;
using Ascenso.Plataforma.Application.Comunicaciones.Comandos.ConfigurarRecordatoriosComite;
using Ascenso.Plataforma.Application.Comunicaciones.Consultas.ObtenerConfiguracionRecordatoriosComite;
using Ascenso.Plataforma.Application.Comunicaciones.DTOs;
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
}

public sealed record ConfigurarRecordatoriosComiteRequest(
    IReadOnlyList<int>? DiasAnticipacion = null,
    bool? Activo = null);
