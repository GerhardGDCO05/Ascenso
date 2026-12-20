using Ascenso.Plataforma.Application.Identidad.DTOs;
using Ascenso.Plataforma.Application.Mensajeria.Comandos.CrearConsulta;
using Ascenso.Plataforma.Application.Mensajeria.Comandos.EnviarMensajeConsulta;
using Ascenso.Plataforma.Application.Mensajeria.Consultas.ListarMisConsultas;
using Ascenso.Plataforma.Application.Mensajeria.Consultas.ObtenerConsulta;
using Ascenso.Plataforma.Application.Mensajeria.Consultas.SincronizarMensajesConsulta;
using Ascenso.Plataforma.Application.Mensajeria.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Plataforma.Api.Controllers.v1;

/// <summary>
/// Gestión de consultas contextuales y mensajería del lado postulante/becario (RF-32 / HU 32.1).
/// No exige 2FA porque POSTULANTE y BECARIO tienen <c>Exige2FA = false</c> según RN-PLT-01.
/// </summary>
[ApiController]
[Authorize]
[Route("api/v1/consultas")]
public sealed class ConsultasController : ControllerBase
{
    private readonly CrearConsultaCommandHandler _crearConsultaHandler;
    private readonly EnviarMensajeConsultaCommandHandler _enviarMensajeHandler;
    private readonly ListarMisConsultasQueryHandler _listarMisConsultasHandler;
    private readonly ObtenerConsultaQueryHandler _obtenerConsultaHandler;
    private readonly SincronizarMensajesConsultaQueryHandler _sincronizarMensajesHandler;

    public ConsultasController(
        CrearConsultaCommandHandler crearConsultaHandler,
        EnviarMensajeConsultaCommandHandler enviarMensajeHandler,
        ListarMisConsultasQueryHandler listarMisConsultasHandler,
        ObtenerConsultaQueryHandler obtenerConsultaHandler,
        SincronizarMensajesConsultaQueryHandler sincronizarMensajesHandler)
    {
        ArgumentNullException.ThrowIfNull(crearConsultaHandler);
        ArgumentNullException.ThrowIfNull(enviarMensajeHandler);
        ArgumentNullException.ThrowIfNull(listarMisConsultasHandler);
        ArgumentNullException.ThrowIfNull(obtenerConsultaHandler);
        ArgumentNullException.ThrowIfNull(sincronizarMensajesHandler);

        _crearConsultaHandler = crearConsultaHandler;
        _enviarMensajeHandler = enviarMensajeHandler;
        _listarMisConsultasHandler = listarMisConsultasHandler;
        _obtenerConsultaHandler = obtenerConsultaHandler;
        _sincronizarMensajesHandler = sincronizarMensajesHandler;
    }

    [HttpPost]
    [ProducesResponseType(typeof(ConsultaDetalleDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<ConsultaDetalleDto>> Crear(
        [FromBody] CrearConsultaSolicitud solicitud,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(solicitud);

        var resultado = await _crearConsultaHandler.EjecutarAsync(
            new CrearConsultaCommand(
                solicitud.TipoReferencia,
                solicitud.ReferenciaId,
                solicitud.ProgramaId,
                solicitud.Asunto,
                solicitud.MensajeInicial),
            cancellationToken);

        return CreatedAtAction(
            nameof(ObtenerPorId),
            new { consultaId = resultado.Id },
            resultado);
    }

    [HttpGet("mias")]
    [ProducesResponseType(typeof(ListaPaginadaDto<ConsultaResumenDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<ListaPaginadaDto<ConsultaResumenDto>>> ListarMias(
        [FromQuery] string? estado = null,
        [FromQuery] string? tipoReferencia = null,
        [FromQuery] int pagina = 1,
        [FromQuery] int tamanoPagina = 10,
        CancellationToken cancellationToken = default)
    {
        var resultado = await _listarMisConsultasHandler.EjecutarAsync(
            new ListarMisConsultasQuery(estado, tipoReferencia, pagina, tamanoPagina),
            cancellationToken);

        return Ok(resultado);
    }

    [HttpGet("{consultaId:guid}")]
    [ProducesResponseType(typeof(ConsultaDetalleDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ConsultaDetalleDto>> ObtenerPorId(
        [FromRoute] Guid consultaId,
        CancellationToken cancellationToken = default)
    {
        var resultado = await _obtenerConsultaHandler.EjecutarAsync(
            new ObtenerConsultaQuery(consultaId),
            cancellationToken);

        return Ok(resultado);
    }

    [HttpGet("{consultaId:guid}/mensajes")]
    [ProducesResponseType(typeof(ResultadoSincronizacionMensajesDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ResultadoSincronizacionMensajesDto>> SincronizarMensajes(
        [FromRoute] Guid consultaId,
        [FromQuery] DateTimeOffset? despuesDeFechaUtc = null,
        [FromQuery] Guid? despuesDeMensajeId = null,
        [FromQuery] int? limite = null,
        CancellationToken cancellationToken = default)
    {
        var resultado = await _sincronizarMensajesHandler.EjecutarAsync(
            new SincronizarMensajesConsultaQuery(consultaId, despuesDeFechaUtc, despuesDeMensajeId, limite),
            cancellationToken);

        return Ok(resultado);
    }

    [HttpPost("{consultaId:guid}/mensajes")]
    [ProducesResponseType(typeof(MensajeConsultaDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<MensajeConsultaDto>> EnviarMensaje(
        [FromRoute] Guid consultaId,
        [FromBody] EnviarMensajeSolicitud solicitud,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(solicitud);

        var resultado = await _enviarMensajeHandler.EjecutarAsync(
            new EnviarMensajeConsultaCommand(consultaId, solicitud.Contenido),
            cancellationToken);

        return StatusCode(StatusCodes.Status201Created, resultado);
    }
}

public sealed record CrearConsultaSolicitud(
    string TipoReferencia,
    Guid ReferenciaId,
    Guid ProgramaId,
    string Asunto,
    string MensajeInicial);

public sealed record EnviarMensajeSolicitud(string Contenido);
