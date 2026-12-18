using Ascenso.Plataforma.Api.Seguridad;
using Ascenso.Plataforma.Application.Identidad.DTOs;
using Ascenso.Plataforma.Application.Mensajeria.Comandos.CerrarConsulta;
using Ascenso.Plataforma.Application.Mensajeria.Comandos.ResponderConsultaEquipo;
using Ascenso.Plataforma.Application.Mensajeria.Consultas.ListarBandejaConsultasEquipo;
using Ascenso.Plataforma.Application.Mensajeria.Consultas.ObtenerConsultaEquipo;
using Ascenso.Plataforma.Application.Mensajeria.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Ascenso.Plataforma.Api.Controllers.v1;

/// <summary>
/// Bandeja de seguimiento, respuesta en tiempo real y cierre de consultas del equipo de la Fundación (RF-32 / HU 32.2).
/// Exige permisos PBAC oficiales y segundo factor (2FA) activo según RN-PLT-01.
/// </summary>
[ApiController]
[Authorize(Policy = PoliticasPermisosPlataforma.AtencionMensajeria)]
[TypeFilter(typeof(FiltroSegundoFactorRequerido))]
[Route("api/v1/equipo/consultas")]
public sealed class ConsultasEquipoController : ControllerBase
{
    private readonly ListarBandejaConsultasEquipoQueryHandler _listarBandejaHandler;
    private readonly ObtenerConsultaEquipoQueryHandler _obtenerConsultaEquipoHandler;
    private readonly ResponderConsultaEquipoCommandHandler _responderEquipoHandler;
    private readonly CerrarConsultaCommandHandler _cerrarConsultaHandler;

    public ConsultasEquipoController(
        ListarBandejaConsultasEquipoQueryHandler listarBandejaHandler,
        ObtenerConsultaEquipoQueryHandler obtenerConsultaEquipoHandler,
        ResponderConsultaEquipoCommandHandler responderEquipoHandler,
        CerrarConsultaCommandHandler cerrarConsultaHandler)
    {
        ArgumentNullException.ThrowIfNull(listarBandejaHandler);
        ArgumentNullException.ThrowIfNull(obtenerConsultaEquipoHandler);
        ArgumentNullException.ThrowIfNull(responderEquipoHandler);
        ArgumentNullException.ThrowIfNull(cerrarConsultaHandler);

        _listarBandejaHandler = listarBandejaHandler;
        _obtenerConsultaEquipoHandler = obtenerConsultaEquipoHandler;
        _responderEquipoHandler = responderEquipoHandler;
        _cerrarConsultaHandler = cerrarConsultaHandler;
    }

    [HttpGet]
    [ProducesResponseType(typeof(ListaPaginadaDto<ConsultaBandejaEquipoDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<ListaPaginadaDto<ConsultaBandejaEquipoDto>>> ListarBandeja(
        [FromQuery] string? estado = null,
        [FromQuery] string? tipoReferencia = null,
        [FromQuery] Guid? programaId = null,
        [FromQuery] int pagina = 1,
        [FromQuery] int tamanoPagina = 10,
        CancellationToken cancellationToken = default)
    {
        var resultado = await _listarBandejaHandler.EjecutarAsync(
            new ListarBandejaConsultasEquipoQuery(estado, tipoReferencia, programaId, pagina, tamanoPagina),
            cancellationToken);

        return Ok(resultado);
    }

    [HttpGet("{consultaId:guid}")]
    [ProducesResponseType(typeof(ConsultaDetalleEquipoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ConsultaDetalleEquipoDto>> ObtenerPorId(
        [FromRoute] Guid consultaId,
        CancellationToken cancellationToken = default)
    {
        var resultado = await _obtenerConsultaEquipoHandler.EjecutarAsync(
            new ObtenerConsultaEquipoQuery(consultaId),
            cancellationToken);

        return Ok(resultado);
    }

    [HttpPost("{consultaId:guid}/respuestas")]
    [ProducesResponseType(typeof(MensajeConsultaDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<MensajeConsultaDto>> Responder(
        [FromRoute] Guid consultaId,
        [FromBody] ResponderConsultaEquipoSolicitud solicitud,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(solicitud);

        var resultado = await _responderEquipoHandler.EjecutarAsync(
            new ResponderConsultaEquipoCommand(consultaId, solicitud.Contenido, solicitud.VersionEsperada),
            cancellationToken);

        return StatusCode(StatusCodes.Status201Created, resultado);
    }

    [HttpPost("{consultaId:guid}/cerrar")]
    [ProducesResponseType(typeof(ConsultaDetalleEquipoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ConsultaDetalleEquipoDto>> Cerrar(
        [FromRoute] Guid consultaId,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] CerrarConsultaSolicitud? solicitud = null,
        CancellationToken cancellationToken = default)
    {
        var resultado = await _cerrarConsultaHandler.EjecutarAsync(
            new CerrarConsultaCommand(
                consultaId,
                solicitud?.VersionEsperada,
                solicitud?.NotaInterna),
            cancellationToken);

        return Ok(resultado);
    }
}

public sealed record ResponderConsultaEquipoSolicitud(string Contenido, int? VersionEsperada = null);

public sealed record CerrarConsultaSolicitud(int? VersionEsperada = null, string? NotaInterna = null);
