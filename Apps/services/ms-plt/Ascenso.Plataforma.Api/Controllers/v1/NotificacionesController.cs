using Ascenso.Plataforma.Api.Seguridad;
using Ascenso.Plataforma.Application.Comunicaciones.Comandos.MarcarNotificacionLeida;
using Ascenso.Plataforma.Application.Comunicaciones.Consultas.ListarMisNotificaciones;
using Ascenso.Plataforma.Application.Comunicaciones.DTOs;
using Ascenso.Plataforma.Application.Identidad.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Plataforma.Api.Controllers.v1;

[ApiController]
[Route("api/v1/notificaciones")]
[Authorize]
[TypeFilter(typeof(FiltroSegundoFactorRequerido))]
public sealed class NotificacionesController : ControllerBase
{
    private readonly ListarMisNotificacionesQueryHandler _listarHandler;
    private readonly MarcarNotificacionLeidaCommandHandler _marcarLeidaHandler;

    public NotificacionesController(
        ListarMisNotificacionesQueryHandler listarHandler,
        MarcarNotificacionLeidaCommandHandler marcarLeidaHandler)
    {
        ArgumentNullException.ThrowIfNull(listarHandler);
        ArgumentNullException.ThrowIfNull(marcarLeidaHandler);

        _listarHandler = listarHandler;
        _marcarLeidaHandler = marcarLeidaHandler;
    }

    /// <summary>
    /// Lista de forma paginada las notificaciones de la bandeja interna del usuario autenticado.
    /// </summary>
    [HttpGet("mias")]
    [ProducesResponseType<ListaPaginadaDto<NotificacionDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<ListaPaginadaDto<NotificacionDto>>> ListarMias(
        [FromQuery] ListarMisNotificacionesRequest request,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);

        var resultado = await _listarHandler.EjecutarAsync(
            new ListarMisNotificacionesQuery(
                request.SoloNoLeidas,
                request.Pagina,
                request.TamanoPagina),
            ct);

        return Ok(resultado);
    }

    /// <summary>
    /// Marca como leída una notificación perteneciente al usuario autenticado.
    /// </summary>
    [HttpPost("{notificacionId:guid}/lectura")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> MarcarComoLeida(Guid notificacionId, CancellationToken ct)
    {
        await _marcarLeidaHandler.EjecutarAsync(
            new MarcarNotificacionLeidaCommand(notificacionId),
            ct);

        return NoContent();
    }
}

public sealed record ListarMisNotificacionesRequest(
    bool SoloNoLeidas = false,
    int Pagina = 1,
    int TamanoPagina = 20);
