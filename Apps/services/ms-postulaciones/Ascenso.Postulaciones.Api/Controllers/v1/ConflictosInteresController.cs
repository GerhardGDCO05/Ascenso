using Ascenso.Postulaciones.Api.Seguridad;
using Ascenso.Postulaciones.Application.Asignaciones.DTOs;
using Ascenso.Postulaciones.Application.ConflictosInteres.Comandos.AsignarDelegadoConflictoInteres;
using Ascenso.Postulaciones.Application.ConflictosInteres.Comandos.RegistrarConflictoInteres;
using Ascenso.Postulaciones.Application.ConflictosInteres.Consultas.ListarConflictosInteres;
using Ascenso.Postulaciones.Application.ConflictosInteres.Consultas.ObtenerConflictosInteresPostulacion;
using Ascenso.Postulaciones.Application.ConflictosInteres.DTOs;
using Ascenso.Postulaciones.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Postulaciones.Api.Controllers.v1;

[ApiController]
[Route("api/v1")]
public sealed class ConflictosInteresController : ControllerBase
{
    private readonly RegistrarConflictoInteresCommandHandler _registrarHandler;
    private readonly ObtenerConflictosInteresPostulacionQueryHandler _obtenerPorPostulacionHandler;
    private readonly ListarConflictosInteresQueryHandler _listarHandler;
    private readonly AsignarDelegadoConflictoInteresCommandHandler _asignarDelegadoHandler;

    public ConflictosInteresController(
        RegistrarConflictoInteresCommandHandler registrarHandler,
        ObtenerConflictosInteresPostulacionQueryHandler obtenerPorPostulacionHandler,
        ListarConflictosInteresQueryHandler listarHandler,
        AsignarDelegadoConflictoInteresCommandHandler asignarDelegadoHandler)
    {
        _registrarHandler = registrarHandler ?? throw new ArgumentNullException(nameof(registrarHandler));
        _obtenerPorPostulacionHandler = obtenerPorPostulacionHandler
            ?? throw new ArgumentNullException(nameof(obtenerPorPostulacionHandler));
        _listarHandler = listarHandler ?? throw new ArgumentNullException(nameof(listarHandler));
        _asignarDelegadoHandler = asignarDelegadoHandler
            ?? throw new ArgumentNullException(nameof(asignarDelegadoHandler));
    }

    [HttpPost("postulaciones/{postulacionId:guid}/conflictos-interes")]
    [Authorize(Policy = PoliticasAutorizacionConflictosInteres.RegistroConflictoInteres)]
    [ProducesResponseType(typeof(ConflictoInteresDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<ConflictoInteresDto>> Registrar(
        [FromRoute] Guid postulacionId,
        [FromBody] RegistrarConflictoInteresRequest? request,
        CancellationToken cancellationToken = default)
    {
        RolConflicto? rolDeclaranteSolicitado = string.IsNullOrWhiteSpace(request?.RolDeclarante)
            ? null
            : ParsearEnum(request.RolDeclarante, (RolConflicto)(-1));

        var ipOrigen = ObtenerIpOrigenConexion();

        var comando = new RegistrarConflictoInteresCommand(
            postulacionId,
            request?.MotivoJustificado ?? string.Empty,
            rolDeclaranteSolicitado,
            ipOrigen);

        var resultado = await _registrarHandler.HandleAsync(comando, cancellationToken);

        return CreatedAtAction(
            nameof(ObtenerPorPostulacion),
            new { postulacionId = resultado.PostulacionId },
            resultado);
    }

    [HttpGet("postulaciones/{postulacionId:guid}/conflictos-interes")]
    [Authorize(Policy = PoliticasAutorizacionConflictosInteres.ConsultaConflictosInteresPostulacion)]
    [ProducesResponseType(typeof(IReadOnlyList<ConflictoInteresDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<ConflictoInteresDto>>> ObtenerPorPostulacion(
        [FromRoute] Guid postulacionId,
        CancellationToken cancellationToken = default)
    {
        var resultado = await _obtenerPorPostulacionHandler.HandleAsync(
            new ObtenerConflictosInteresPostulacionQuery(postulacionId),
            cancellationToken);

        return Ok(resultado);
    }

    [HttpGet("conflictos-interes")]
    [Authorize(Policy = PoliticasAutorizacionConflictosInteres.ListadoAlertasConflictosInteres)]
    [ProducesResponseType(typeof(PaginaDto<ConflictoInteresDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PaginaDto<ConflictoInteresDto>>> Listar(
        [FromQuery] Guid? convocatoriaId = null,
        [FromQuery] string? estadoSeguimiento = null,
        [FromQuery] int pagina = 1,
        [FromQuery] int tamano = 20,
        CancellationToken cancellationToken = default)
    {
        EstadoSeguimientoConflictoInteres? estadoFiltro = string.IsNullOrWhiteSpace(estadoSeguimiento)
            ? null
            : ParsearEnum(estadoSeguimiento, (EstadoSeguimientoConflictoInteres)(-1));

        var resultado = await _listarHandler.HandleAsync(
            new ListarConflictosInteresQuery(convocatoriaId, estadoFiltro, pagina, tamano),
            cancellationToken);

        return Ok(resultado);
    }

    [HttpPost("postulaciones/{postulacionId:guid}/conflictos-interes/{conflictoId:guid}/delegacion")]
    [Authorize(Policy = PoliticasAutorizacionConflictosInteres.GestionDelegacionConflictoInteres)]
    [ProducesResponseType(typeof(ConflictoInteresDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<ConflictoInteresDto>> AsignarDelegado(
        [FromRoute] Guid postulacionId,
        [FromRoute] Guid conflictoId,
        [FromBody] AsignarDelegadoConflictoInteresRequest? request,
        CancellationToken cancellationToken = default)
    {
        var tipoDelegado = ParsearEnum(request?.TipoDelegado, (TipoDelegado)(-1));
        var ipOrigen = ObtenerIpOrigenConexion();

        var comando = new AsignarDelegadoConflictoInteresCommand(
            postulacionId,
            conflictoId,
            request?.UsuarioDelegadoId ?? Guid.Empty,
            tipoDelegado,
            ipOrigen);

        var resultado = await _asignarDelegadoHandler.HandleAsync(comando, cancellationToken);

        return Ok(resultado);
    }

    private static TEnum ParsearEnum<TEnum>(string? codigo, TEnum valorInvalido)
        where TEnum : struct, Enum
    {
        if (string.IsNullOrWhiteSpace(codigo))
        {
            return valorInvalido;
        }

        try
        {
            return CodigoEnum.DesdeCodigo<TEnum>(codigo);
        }
        catch (ArgumentException)
        {
            return valorInvalido;
        }
    }

    private string? ObtenerIpOrigenConexion()
    {
        var ipRemota = HttpContext.Connection.RemoteIpAddress;
        if (ipRemota is null)
        {
            return null;
        }

        var ipNormalizada = ipRemota.IsIPv4MappedToIPv6
            ? ipRemota.MapToIPv4()
            : ipRemota;

        return ipNormalizada.ToString();
    }

    /// <summary>
    /// Cuerpo de solicitud para registrar un conflicto de interés.
    /// No incluye ipOrigen (se extrae en el servidor desde la conexión HTTP) y no debe incluir PII del postulante.
    /// </summary>
    public sealed record class RegistrarConflictoInteresRequest(
        string? MotivoJustificado = null,
        string? RolDeclarante = null);

    public sealed record class AsignarDelegadoConflictoInteresRequest(
        Guid UsuarioDelegadoId = default,
        string? TipoDelegado = null);
}
