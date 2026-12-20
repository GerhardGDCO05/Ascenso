using Ascenso.Plataforma.Api.Seguridad;
using Ascenso.Plataforma.Application.Identidad.Comandos.ActivarUsuarioInterno;
using Ascenso.Plataforma.Application.Identidad.Comandos.ActualizarAsignacionesUsuario;
using Ascenso.Plataforma.Application.Identidad.Comandos.DesactivarUsuarioInterno;
using Ascenso.Plataforma.Application.Identidad.Comandos.RegistrarUsuarioInterno;
using Ascenso.Plataforma.Application.Identidad.Consultas.ListarUsuariosInternos;
using Ascenso.Plataforma.Application.Identidad.Consultas.ObtenerUsuarioInterno;
using Ascenso.Plataforma.Application.Identidad.DTOs;
using Ascenso.Plataforma.Domain.Identidad.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Plataforma.Api.Controllers.v1;

[ApiController]
[Route("api/v1/usuarios-internos")]
[Authorize(Policy = PoliticasPermisosPlataforma.AsignacionRoles)]
[TypeFilter(typeof(FiltroSegundoFactorRequerido))]
public sealed class UsuariosInternosController : ControllerBase
{
    private readonly ListarUsuariosInternosQueryHandler _listarHandler;
    private readonly ObtenerUsuarioInternoQueryHandler _obtenerHandler;
    private readonly RegistrarUsuarioInternoCommandHandler _registrarHandler;
    private readonly ActualizarAsignacionesUsuarioCommandHandler _actualizarAsignacionesHandler;
    private readonly DesactivarUsuarioInternoCommandHandler _desactivarHandler;
    private readonly ActivarUsuarioInternoCommandHandler _activarHandler;

    public UsuariosInternosController(
        ListarUsuariosInternosQueryHandler listarHandler,
        ObtenerUsuarioInternoQueryHandler obtenerHandler,
        RegistrarUsuarioInternoCommandHandler registrarHandler,
        ActualizarAsignacionesUsuarioCommandHandler actualizarAsignacionesHandler,
        DesactivarUsuarioInternoCommandHandler desactivarHandler,
        ActivarUsuarioInternoCommandHandler activarHandler)
    {
        ArgumentNullException.ThrowIfNull(listarHandler);
        ArgumentNullException.ThrowIfNull(obtenerHandler);
        ArgumentNullException.ThrowIfNull(registrarHandler);
        ArgumentNullException.ThrowIfNull(actualizarAsignacionesHandler);
        ArgumentNullException.ThrowIfNull(desactivarHandler);
        ArgumentNullException.ThrowIfNull(activarHandler);

        _listarHandler = listarHandler;
        _obtenerHandler = obtenerHandler;
        _registrarHandler = registrarHandler;
        _actualizarAsignacionesHandler = actualizarAsignacionesHandler;
        _desactivarHandler = desactivarHandler;
        _activarHandler = activarHandler;
    }

    /// <summary>
    /// Lista usuarios internos y enlaces institucionales con filtros opcionales y paginación.
    /// </summary>
    [HttpGet]
    [ProducesResponseType<ListaPaginadaDto<UsuarioInternoResumenDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<ListaPaginadaDto<UsuarioInternoResumenDto>>> Listar(
        [FromQuery] EstadoUsuario? estado = null,
        [FromQuery] string? codigoRol = null,
        [FromQuery] Guid? programaId = null,
        [FromQuery] int pagina = 1,
        [FromQuery] int tamanoPagina = 20,
        CancellationToken ct = default)
    {
        var resultado = await _listarHandler.EjecutarAsync(
            new ListarUsuariosInternosQuery(estado, codigoRol, programaId, pagina, tamanoPagina),
            ct);

        return Ok(resultado);
    }

    /// <summary>
    /// Obtiene el detalle completo de un usuario interno junto con sus asignaciones de rol y alcance.
    /// </summary>
    [HttpGet("{usuarioId:guid}")]
    [ProducesResponseType<UsuarioInternoDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UsuarioInternoDto>> ObtenerPorId(Guid usuarioId, CancellationToken ct)
    {
        var usuario = await _obtenerHandler.EjecutarAsync(new ObtenerUsuarioInternoQuery(usuarioId), ct);
        return Ok(usuario);
    }

    /// <summary>
    /// Registra un usuario interno o enlace institucional con roles, alcance por programa y 2FA obligatorio.
    /// </summary>
    [HttpPost]
    [ProducesResponseType<UsuarioInternoDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<UsuarioInternoDto>> Registrar(
        [FromBody] RegistrarUsuarioInternoRequest request,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);

        var comando = new RegistrarUsuarioInternoCommand(
            request.Nombres,
            request.Apellidos,
            request.Email,
            request.TipoUsuario,
            request.Solicitar2FA,
            request.Asignaciones,
            request.TipoDocumento,
            request.NumeroDocumento,
            request.Telefono);

        var creado = await _registrarHandler.EjecutarAsync(comando, ct);
        return CreatedAtAction(nameof(ObtenerPorId), new { usuarioId = creado.Id }, creado);
    }

    /// <summary>
    /// Actualiza los roles asignados, alcance por programa y exigencia 2FA de un usuario interno.
    /// </summary>
    [HttpPut("{usuarioId:guid}/asignaciones")]
    [ProducesResponseType<UsuarioInternoDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<UsuarioInternoDto>> ActualizarAsignaciones(
        Guid usuarioId,
        [FromBody] ActualizarAsignacionesUsuarioRequest request,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);

        var comando = new ActualizarAsignacionesUsuarioCommand(
            usuarioId,
            request.Solicitar2FA,
            request.Asignaciones,
            request.VersionEsperada);

        var actualizado = await _actualizarAsignacionesHandler.EjecutarAsync(comando, ct);
        return Ok(actualizado);
    }

    /// <summary>
    /// Desactiva lógicamente una cuenta interna y revoca sus sesiones activas en Keycloak de inmediato.
    /// </summary>
    [HttpPost("{usuarioId:guid}/desactivar")]
    [ProducesResponseType<UsuarioInternoDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<UsuarioInternoDto>> Desactivar(
        Guid usuarioId,
        [FromBody] DesactivarUsuarioInternoRequest? request,
        CancellationToken ct)
    {
        var desactivado = await _desactivarHandler.EjecutarAsync(
            new DesactivarUsuarioInternoCommand(usuarioId, request?.Motivo, request?.VersionEsperada),
            ct);

        return Ok(desactivado);
    }

    /// <summary>
    /// Activa o reactiva la cuenta de un usuario interno en MS-PLT y Keycloak.
    /// </summary>
    [HttpPost("{usuarioId:guid}/activar")]
    [ProducesResponseType<UsuarioInternoDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<UsuarioInternoDto>> Activar(
        Guid usuarioId,
        [FromBody] ActivarUsuarioInternoRequest? request,
        CancellationToken ct)
    {
        var activado = await _activarHandler.EjecutarAsync(
            new ActivarUsuarioInternoCommand(usuarioId, request?.VersionEsperada),
            ct);

        return Ok(activado);
    }
}

public sealed record RegistrarUsuarioInternoRequest(
    string Nombres,
    string Apellidos,
    string Email,
    TipoUsuario TipoUsuario,
    bool Solicitar2FA,
    IReadOnlyCollection<AsignacionRolSolicitudDto> Asignaciones,
    string? TipoDocumento = null,
    string? NumeroDocumento = null,
    string? Telefono = null);

public sealed record ActualizarAsignacionesUsuarioRequest(
    bool Solicitar2FA,
    IReadOnlyCollection<AsignacionRolSolicitudDto> Asignaciones,
    int? VersionEsperada = null);

public sealed record DesactivarUsuarioInternoRequest(
    string? Motivo = null,
    int? VersionEsperada = null);

public sealed record ActivarUsuarioInternoRequest(int? VersionEsperada = null);
