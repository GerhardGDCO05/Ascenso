using Ascenso.Postulaciones.Api.Seguridad;
using Ascenso.Postulaciones.Application.Postulaciones.Comandos.AprobarDocumentoPostulacion;
using Ascenso.Postulaciones.Application.Postulaciones.Comandos.ReabrirSubsanacionDocumental;
using Ascenso.Postulaciones.Application.Postulaciones.Comandos.RechazarDocumentoPostulacion;
using Ascenso.Postulaciones.Application.Postulaciones.Comandos.SubsanarDocumentoPostulacion;
using Ascenso.Postulaciones.Application.Postulaciones.Consultas.ListarMisPostulaciones;
using Ascenso.Postulaciones.Application.Postulaciones.Consultas.ObtenerMiPostulacion;
using Ascenso.Postulaciones.Application.Postulaciones.Consultas.ObtenerVerificacionElegibilidad;
using Ascenso.Postulaciones.Application.Postulaciones.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Postulaciones.Api.Controllers.v1;

public sealed record RechazarDocumentoPostulacionRequest(
    string MotivoRechazo,
    DateTimeOffset? FechaLimiteCorreccion = null);

public sealed record SubsanarDocumentoPostulacionRequest(IFormFile Archivo);

public sealed record ReabrirSubsanacionDocumentalRequest(
    string Justificacion,
    DateTimeOffset NuevaFechaLimiteCorreccion);

[ApiController]
[Authorize]
[Route("api/v1/postulaciones")]
public sealed class PostulacionesController : ControllerBase
{
    private static readonly string[] _rolesAdministrativosElegibilidad =
    [
        PoliticasAutorizacionRubricas.RolCoordinadorPrograma,
        "DIRECCION",
        "AUDITOR_INTERNO",
        "AUDITOR_EXTERNO"
    ];

    private readonly ListarMisPostulacionesQueryHandler _listarMiasHandler;
    private readonly ObtenerMiPostulacionQueryHandler _obtenerMiaHandler;
    private readonly ObtenerVerificacionElegibilidadQueryHandler _obtenerVerificacionHandler;
    private readonly AprobarDocumentoPostulacionCommandHandler _aprobarDocumentoHandler;
    private readonly RechazarDocumentoPostulacionCommandHandler _rechazarDocumentoHandler;
    private readonly SubsanarDocumentoPostulacionCommandHandler _subsanarDocumentoHandler;
    private readonly ReabrirSubsanacionDocumentalCommandHandler _reabrirSubsanacionHandler;

    public PostulacionesController(
        ListarMisPostulacionesQueryHandler listarMiasHandler,
        ObtenerMiPostulacionQueryHandler obtenerMiaHandler,
        ObtenerVerificacionElegibilidadQueryHandler obtenerVerificacionHandler,
        AprobarDocumentoPostulacionCommandHandler aprobarDocumentoHandler,
        RechazarDocumentoPostulacionCommandHandler rechazarDocumentoHandler,
        SubsanarDocumentoPostulacionCommandHandler subsanarDocumentoHandler,
        ReabrirSubsanacionDocumentalCommandHandler reabrirSubsanacionHandler)
    {
        _listarMiasHandler = listarMiasHandler
            ?? throw new ArgumentNullException(nameof(listarMiasHandler));
        _obtenerMiaHandler = obtenerMiaHandler
            ?? throw new ArgumentNullException(nameof(obtenerMiaHandler));
        _obtenerVerificacionHandler = obtenerVerificacionHandler
            ?? throw new ArgumentNullException(nameof(obtenerVerificacionHandler));
        _aprobarDocumentoHandler = aprobarDocumentoHandler
            ?? throw new ArgumentNullException(nameof(aprobarDocumentoHandler));
        _rechazarDocumentoHandler = rechazarDocumentoHandler
            ?? throw new ArgumentNullException(nameof(rechazarDocumentoHandler));
        _subsanarDocumentoHandler = subsanarDocumentoHandler
            ?? throw new ArgumentNullException(nameof(subsanarDocumentoHandler));
        _reabrirSubsanacionHandler = reabrirSubsanacionHandler
            ?? throw new ArgumentNullException(nameof(reabrirSubsanacionHandler));
    }

    [HttpGet("mias")]
    [ProducesResponseType(typeof(IReadOnlyList<PostulacionResumenDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IReadOnlyList<PostulacionResumenDto>>> ListarMias(
        CancellationToken cancellationToken = default)
    {
        var resultado = await _listarMiasHandler.HandleAsync(
            new ListarMisPostulacionesQuery(),
            cancellationToken);

        return Ok(resultado);
    }

    [HttpGet("{postulacionId:guid}")]
    [ProducesResponseType(typeof(PostulacionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PostulacionDto>> ObtenerPorId(
        Guid postulacionId,
        CancellationToken cancellationToken = default)
    {
        var resultado = await _obtenerMiaHandler.HandleAsync(
            new ObtenerMiPostulacionQuery(postulacionId),
            cancellationToken);

        return Ok(resultado);
    }

    [HttpGet("{postulacionId:guid}/verificacion-elegibilidad")]
    [ProducesResponseType(typeof(VerificacionElegibilidadDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<VerificacionElegibilidadDto>> ObtenerVerificacionElegibilidad(
        Guid postulacionId,
        CancellationToken cancellationToken = default)
    {
        var esRolAdministrativoAutorizado = _rolesAdministrativosElegibilidad.Any(User.IsInRole);
        var resultado = await _obtenerVerificacionHandler.HandleAsync(
            new ObtenerVerificacionElegibilidadQuery(postulacionId, esRolAdministrativoAutorizado),
            cancellationToken);

        return Ok(resultado);
    }

    [HttpPost("{postulacionId:guid}/documentos/{documentoRequeridoId:guid}/aprobar")]
    [Authorize(Policy = PoliticasAutorizacionRubricas.CoordinadorPrograma)]
    [ProducesResponseType(typeof(PostulacionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<PostulacionDto>> AprobarDocumento(
        Guid postulacionId,
        Guid documentoRequeridoId,
        CancellationToken cancellationToken = default)
    {
        var resultado = await _aprobarDocumentoHandler.HandleAsync(
            new AprobarDocumentoPostulacionCommand(postulacionId, documentoRequeridoId),
            cancellationToken);

        return Ok(resultado);
    }

    [HttpPost("{postulacionId:guid}/documentos/{documentoRequeridoId:guid}/rechazar")]
    [Authorize(Policy = PoliticasAutorizacionRubricas.CoordinadorPrograma)]
    [ProducesResponseType(typeof(DocumentoPostulacionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<DocumentoPostulacionDto>> RechazarDocumento(
        Guid postulacionId,
        Guid documentoRequeridoId,
        [FromBody] RechazarDocumentoPostulacionRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var resultado = await _rechazarDocumentoHandler.HandleAsync(
            new RechazarDocumentoPostulacionCommand(
                postulacionId,
                documentoRequeridoId,
                request.MotivoRechazo,
                request.FechaLimiteCorreccion),
            cancellationToken);

        return Ok(resultado);
    }

    [HttpPut("{postulacionId:guid}/documentos/{documentoRequeridoId:guid}/subsanar")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(10_485_760)]
    [RequestFormLimits(MultipartBodyLengthLimit = 10_485_760)]
    [ProducesResponseType(typeof(DocumentoPostulacionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<DocumentoPostulacionDto>> SubsanarDocumento(
        Guid postulacionId,
        Guid documentoRequeridoId,
        [FromForm] SubsanarDocumentoPostulacionRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Archivo);

        await using var flujo = request.Archivo.OpenReadStream();
        var resultado = await _subsanarDocumentoHandler.HandleAsync(
            new SubsanarDocumentoPostulacionCommand(
                postulacionId,
                documentoRequeridoId,
                request.Archivo.FileName,
                request.Archivo.ContentType ?? string.Empty,
                flujo),
            cancellationToken);

        return Ok(resultado);
    }

    [HttpPost("{postulacionId:guid}/reabrir-subsanacion")]
    [Authorize(Policy = PoliticasAutorizacionRubricas.CoordinadorPrograma)]
    [ProducesResponseType(typeof(PostulacionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<PostulacionDto>> ReabrirSubsanacion(
        Guid postulacionId,
        [FromBody] ReabrirSubsanacionDocumentalRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var resultado = await _reabrirSubsanacionHandler.HandleAsync(
            new ReabrirSubsanacionDocumentalCommand(
                postulacionId,
                request.Justificacion,
                request.NuevaFechaLimiteCorreccion),
            cancellationToken);

        return Ok(resultado);
    }
}
