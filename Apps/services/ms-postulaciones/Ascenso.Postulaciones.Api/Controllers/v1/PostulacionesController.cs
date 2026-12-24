using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Json;
using Ascenso.Postulaciones.Api.Seguridad;
using Ascenso.Postulaciones.Application.Postulaciones.Comandos.AnularElegibilidad;
using Ascenso.Postulaciones.Application.Postulaciones.Comandos.AprobarDocumentoPostulacion;
using Ascenso.Postulaciones.Application.Postulaciones.Comandos.ReabrirSubsanacionDocumental;
using Ascenso.Postulaciones.Application.Postulaciones.Comandos.RechazarDocumentoPostulacion;
using Ascenso.Postulaciones.Application.Postulaciones.Comandos.RetirarPostulacion;
using Ascenso.Postulaciones.Application.Postulaciones.Comandos.SubsanarDocumentoPostulacion;
using Ascenso.Postulaciones.Application.Postulaciones.Consultas.ListarMisPostulaciones;
using Ascenso.Postulaciones.Application.Postulaciones.Consultas.ListarPostulacionesEquipo;
using Ascenso.Postulaciones.Application.Postulaciones.Consultas.ObtenerArchivoDocumentoPostulacion;
using Ascenso.Postulaciones.Application.Postulaciones.Consultas.ObtenerMiPostulacion;
using Ascenso.Postulaciones.Application.Postulaciones.Consultas.ObtenerVerificacionElegibilidad;
using Ascenso.Postulaciones.Application.Postulaciones.DTOs;
using Ascenso.Postulaciones.Domain.Excepciones;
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

public sealed record AnularElegibilidadRequest(
    string Justificacion,
    int? VersionEsperada = null);

public sealed record RetirarPostulacionRequest(
    int? VersionEsperada = null,
    string? Motivo = null);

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

    private static readonly string[] _rolesAccesoGlobalLectura =
    [
        "DIRECCION",
        "AUDITOR_INTERNO",
        "AUDITOR_EXTERNO"
    ];

    private readonly ListarMisPostulacionesQueryHandler _listarMiasHandler;
    private readonly ListarPostulacionesEquipoQueryHandler _listarEquipoHandler;
    private readonly ObtenerArchivoDocumentoPostulacionQueryHandler _obtenerArchivoDocumentoHandler;
    private readonly ObtenerMiPostulacionQueryHandler _obtenerMiaHandler;
    private readonly ObtenerVerificacionElegibilidadQueryHandler _obtenerVerificacionHandler;
    private readonly AnularElegibilidadCommandHandler _anularElegibilidadHandler;
    private readonly AprobarDocumentoPostulacionCommandHandler _aprobarDocumentoHandler;
    private readonly RechazarDocumentoPostulacionCommandHandler _rechazarDocumentoHandler;
    private readonly SubsanarDocumentoPostulacionCommandHandler _subsanarDocumentoHandler;
    private readonly ReabrirSubsanacionDocumentalCommandHandler _reabrirSubsanacionHandler;
    private readonly RetirarPostulacionCommandHandler _retirarPostulacionHandler;
    private readonly OpcionesSeguridadElegibilidad _opcionesSeguridad;

    public PostulacionesController(
        ListarMisPostulacionesQueryHandler listarMiasHandler,
        ListarPostulacionesEquipoQueryHandler listarEquipoHandler,
        ObtenerArchivoDocumentoPostulacionQueryHandler obtenerArchivoDocumentoHandler,
        ObtenerMiPostulacionQueryHandler obtenerMiaHandler,
        ObtenerVerificacionElegibilidadQueryHandler obtenerVerificacionHandler,
        AnularElegibilidadCommandHandler anularElegibilidadHandler,
        AprobarDocumentoPostulacionCommandHandler aprobarDocumentoHandler,
        RechazarDocumentoPostulacionCommandHandler rechazarDocumentoHandler,
        SubsanarDocumentoPostulacionCommandHandler subsanarDocumentoHandler,
        ReabrirSubsanacionDocumentalCommandHandler reabrirSubsanacionHandler,
        RetirarPostulacionCommandHandler retirarPostulacionHandler,
        OpcionesSeguridadElegibilidad opcionesSeguridad)
    {
        _listarMiasHandler = listarMiasHandler
            ?? throw new ArgumentNullException(nameof(listarMiasHandler));
        _listarEquipoHandler = listarEquipoHandler
            ?? throw new ArgumentNullException(nameof(listarEquipoHandler));
        _obtenerArchivoDocumentoHandler = obtenerArchivoDocumentoHandler
            ?? throw new ArgumentNullException(nameof(obtenerArchivoDocumentoHandler));
        _obtenerMiaHandler = obtenerMiaHandler
            ?? throw new ArgumentNullException(nameof(obtenerMiaHandler));
        _obtenerVerificacionHandler = obtenerVerificacionHandler
            ?? throw new ArgumentNullException(nameof(obtenerVerificacionHandler));
        _anularElegibilidadHandler = anularElegibilidadHandler
            ?? throw new ArgumentNullException(nameof(anularElegibilidadHandler));
        _aprobarDocumentoHandler = aprobarDocumentoHandler
            ?? throw new ArgumentNullException(nameof(aprobarDocumentoHandler));
        _rechazarDocumentoHandler = rechazarDocumentoHandler
            ?? throw new ArgumentNullException(nameof(rechazarDocumentoHandler));
        _subsanarDocumentoHandler = subsanarDocumentoHandler
            ?? throw new ArgumentNullException(nameof(subsanarDocumentoHandler));
        _reabrirSubsanacionHandler = reabrirSubsanacionHandler
            ?? throw new ArgumentNullException(nameof(reabrirSubsanacionHandler));
        _retirarPostulacionHandler = retirarPostulacionHandler
            ?? throw new ArgumentNullException(nameof(retirarPostulacionHandler));
        _opcionesSeguridad = opcionesSeguridad
            ?? throw new ArgumentNullException(nameof(opcionesSeguridad));
    }

    [HttpGet]
    [Authorize(Policy = PoliticasAutorizacionDocumentosPostulacion.LecturaEquipo)]
    [ProducesResponseType(typeof(ListaPaginadaPostulacionesDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<ListaPaginadaPostulacionesDto>> ListarEquipo(
        [FromQuery] Guid? convocatoriaId = null,
        [FromQuery] string? estado = null,
        [FromQuery] string? busqueda = null,
        [FromQuery] int pagina = 1,
        [FromQuery] int tamanioPagina = 20,
        CancellationToken cancellationToken = default)
    {
        var resultado = await _listarEquipoHandler.HandleAsync(
            new ListarPostulacionesEquipoQuery(
                convocatoriaId,
                estado,
                busqueda,
                pagina,
                tamanioPagina,
                EsAccesoGlobalEquipo(User),
                ExtraerProgramasAutorizados(User)),
            cancellationToken);

        return Ok(resultado);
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
            new ObtenerMiPostulacionQuery(
                postulacionId,
                TienePermisoLecturaEquipo(User),
                EsAccesoGlobalEquipo(User),
                ExtraerProgramasAutorizados(User)),
            cancellationToken);

        return Ok(resultado);
    }

    [HttpGet("{postulacionId:guid}/documentos/{documentoRequeridoId:guid}/archivo")]
    [ProducesResponseType(typeof(FileStreamResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> ObtenerArchivoDocumento(
        Guid postulacionId,
        Guid documentoRequeridoId,
        [FromQuery] int? version = null,
        CancellationToken cancellationToken = default)
    {
        var resultado = await _obtenerArchivoDocumentoHandler.HandleAsync(
            new ObtenerArchivoDocumentoPostulacionQuery(
                postulacionId,
                documentoRequeridoId,
                version,
                TienePermisoLecturaEquipo(User),
                EsAccesoGlobalEquipo(User),
                ExtraerProgramasAutorizados(User)),
            cancellationToken);

        var nombreAscii = string.Concat(
            resultado.NombreArchivo.Select(ch => ch is >= (char)32 and <= (char)126 && ch is not '"' and not '\\' ? ch : '_'));
        if (string.IsNullOrWhiteSpace(nombreAscii))
        {
            nombreAscii = "documento";
        }

        var disposition = new ContentDispositionHeaderValue("inline")
        {
            FileName = $"\"{nombreAscii}\"",
            FileNameStar = resultado.NombreArchivo
        };
        Response.Headers.ContentDisposition = disposition.ToString();

        return File(resultado.Contenido, resultado.TipoMime);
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
        var esRolAdministrativoAutorizado = _rolesAdministrativosElegibilidad.Any(User.IsInRole)
            || TienePermisoLecturaEquipo(User);
        var puedeEvaluarAnulacion = User.IsInRole(PoliticasAutorizacionElegibilidad.RolCoordinadorPrograma)
            || User.IsInRole(PoliticasAutorizacionElegibilidad.RolDireccion);

        var resultado = await _obtenerVerificacionHandler.HandleAsync(
            new ObtenerVerificacionElegibilidadQuery(
                postulacionId,
                esRolAdministrativoAutorizado,
                puedeEvaluarAnulacion,
                EsAccesoGlobalEquipo(User),
                ExtraerProgramasAutorizados(User)),
            cancellationToken);

        return Ok(resultado);
    }

    [HttpPost("{postulacionId:guid}/anular-elegibilidad")]
    [Authorize(Policy = PoliticasAutorizacionElegibilidad.AnulacionElegibilidad)]
    [ProducesResponseType(typeof(PostulacionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<PostulacionDto>> AnularElegibilidad(
        Guid postulacionId,
        [FromBody] AnularElegibilidadRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (_opcionesSeguridad.Validar2FaEnAnulacion && !TieneSegundoFactorActivo(User))
        {
            throw new SegundoFactorRequeridoException();
        }

        var esDireccion = User.IsInRole(PoliticasAutorizacionElegibilidad.RolDireccion);
        var programasAutorizados = ExtraerProgramasAutorizados(User);

        var resultado = await _anularElegibilidadHandler.HandleAsync(
            new AnularElegibilidadCommand(
                postulacionId,
                request.Justificacion,
                request.VersionEsperada,
                esDireccion,
                programasAutorizados),
            cancellationToken);

        return Ok(resultado);
    }

    private static bool TienePermisoLecturaEquipo(ClaimsPrincipal usuario)
        => EvaluadorPermisosPbac.TieneAlgunoDePermisos(
            usuario,
            PoliticasAutorizacionDocumentosPostulacion.PermisoLeerTodas,
            PoliticasAutorizacionDocumentosPostulacion.PermisoRevisarDocumentos);

    private static bool EsAccesoGlobalEquipo(ClaimsPrincipal usuario)
        => _rolesAccesoGlobalLectura.Any(usuario.IsInRole);

    private static bool TieneSegundoFactorActivo(ClaimsPrincipal usuario)
    {
        var amrClaims = usuario.FindAll("amr")
            .SelectMany(c => ExtraerValoresClaim(c.Value));

        if (amrClaims.Any(v => v is "otp" or "totp" or "mfa"))
        {
            return true;
        }

        var acrClaims = usuario.FindAll("acr")
            .Select(c => c.Value.Trim());

        return acrClaims.Any(v =>
            string.Equals(v, "2fa", StringComparison.OrdinalIgnoreCase)
            || string.Equals(v, "aal2", StringComparison.OrdinalIgnoreCase)
            || string.Equals(v, "urn:ascenso:loa:2fa", StringComparison.OrdinalIgnoreCase));
    }

    private static Guid[]? ExtraerProgramasAutorizados(ClaimsPrincipal usuario)
    {
        var claims = usuario.FindAll("programa_ids").ToArray();
        if (claims.Length == 0)
        {
            return null;
        }

        var ids = new List<Guid>();
        foreach (var claim in claims)
        {
            foreach (var token in ExtraerValoresClaim(claim.Value))
            {
                if (Guid.TryParse(token, out var programaId) && programaId != Guid.Empty)
                {
                    ids.Add(programaId);
                }
            }
        }

        return [.. ids];
    }

    private static IEnumerable<string> ExtraerValoresClaim(string valor)
    {
        var limpio = valor?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(limpio))
        {
            return [];
        }

        if (limpio.StartsWith('['))
        {
            try
            {
                var arreglo = JsonSerializer.Deserialize<string[]>(limpio);
                if (arreglo is not null)
                {
                    return arreglo
                        .Where(s => !string.IsNullOrWhiteSpace(s))
                        .Select(s => s.Trim().ToLowerInvariant());
                }
            }
            catch (JsonException)
            {
                // Si el claim no es JSON válido, se procesa como lista delimitada.
            }
        }

        return limpio
            .Split([',', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(s => s.ToLowerInvariant());
    }

    [HttpPost("{postulacionId:guid}/documentos/{documentoRequeridoId:guid}/aprobar")]
    [Authorize(Policy = PoliticasAutorizacionDocumentosPostulacion.RevisionDocumentos)]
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
            new AprobarDocumentoPostulacionCommand(
                postulacionId,
                documentoRequeridoId,
                EsAccesoGlobalEquipo(User),
                ExtraerProgramasAutorizados(User)),
            cancellationToken);

        return Ok(resultado);
    }

    [HttpPost("{postulacionId:guid}/documentos/{documentoRequeridoId:guid}/rechazar")]
    [Authorize(Policy = PoliticasAutorizacionDocumentosPostulacion.RevisionDocumentos)]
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
                request.FechaLimiteCorreccion,
                EsAccesoGlobalEquipo(User),
                ExtraerProgramasAutorizados(User)),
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
    [Authorize(Policy = PoliticasAutorizacionDocumentosPostulacion.RevisionDocumentos)]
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
                request.NuevaFechaLimiteCorreccion,
                EsAccesoGlobalEquipo(User),
                ExtraerProgramasAutorizados(User)),
            cancellationToken);

        return Ok(resultado);
    }

    [HttpPost("{postulacionId:guid}/retirar")]
    [ProducesResponseType(typeof(PostulacionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PostulacionDto>> Retirar(
        Guid postulacionId,
        [FromBody] RetirarPostulacionRequest? request = null,
        CancellationToken cancellationToken = default)
    {
        var resultado = await _retirarPostulacionHandler.HandleAsync(
            new RetirarPostulacionCommand(
                postulacionId,
                request?.VersionEsperada,
                request?.Motivo),
            cancellationToken);

        return Ok(resultado);
    }
}
