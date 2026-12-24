using System.Security.Claims;
using System.Text.Json;
using Ascenso.Programas.Api.Seguridad;
using Ascenso.Programas.Application.Convocatorias.Comandos.AgregarDocumentoRequerido;
using Ascenso.Programas.Application.Convocatorias.Comandos.CancelarConvocatoria;
using Ascenso.Programas.Application.Convocatorias.Comandos.CerrarConvocatoriaManual;
using Ascenso.Programas.Application.Convocatorias.Comandos.CrearConvocatoriaBorrador;
using Ascenso.Programas.Application.Convocatorias.Comandos.EditarConvocatoriaBorrador;
using Ascenso.Programas.Application.Convocatorias.Comandos.EditarDocumentoRequerido;
using Ascenso.Programas.Application.Convocatorias.Comandos.EliminarDocumentoRequerido;
using Ascenso.Programas.Application.Convocatorias.Comandos.PublicarConvocatoria;
using Ascenso.Programas.Application.Convocatorias.Consultas.ConsultarConvocatorias;
using Ascenso.Programas.Application.Convocatorias.Consultas.ConsultarDocumentosRequeridos;
using Ascenso.Programas.Application.Convocatorias.Consultas.ObtenerConvocatoriaPorId;
using Ascenso.Programas.Application.Convocatorias.DTOs;
using Ascenso.Programas.Application.Donantes.DTOs;
using Ascenso.Programas.Domain.Excepciones;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Programas.Api.Controllers.v1;

/// <summary>
/// API pública de convocatorias: borradores, publicación, cierre manual, cancelación,
/// consulta y documentos requeridos.
/// </summary>
[ApiController]
[Route("api/v1/convocatorias")]
public sealed class ConvocatoriasController : ControllerBase
{
    private static readonly string[] _rolesAccesoGlobal =
    [
        "DIRECCION",
        "AUDITOR_INTERNO",
        "AUDITOR_EXTERNO"
    ];

    private readonly CrearConvocatoriaBorradorCommandHandler _crearHandler;
    private readonly EditarConvocatoriaBorradorCommandHandler _editarHandler;
    private readonly PublicarConvocatoriaCommandHandler _publicarHandler;
    private readonly CerrarConvocatoriaManualCommandHandler _cerrarManualHandler;
    private readonly CancelarConvocatoriaCommandHandler _cancelarHandler;
    private readonly AgregarDocumentoRequeridoCommandHandler _agregarDocumentoHandler;
    private readonly EditarDocumentoRequeridoCommandHandler _editarDocumentoHandler;
    private readonly EliminarDocumentoRequeridoCommandHandler _eliminarDocumentoHandler;
    private readonly ConsultarConvocatoriasQueryHandler _consultarHandler;
    private readonly ObtenerConvocatoriaPorIdQueryHandler _obtenerPorIdHandler;
    private readonly ConsultarDocumentosRequeridosQueryHandler _consultarDocumentosHandler;
    private readonly OpcionesSeguridadConvocatorias _opcionesSeguridad;

    public ConvocatoriasController(
        CrearConvocatoriaBorradorCommandHandler crearHandler,
        EditarConvocatoriaBorradorCommandHandler editarHandler,
        PublicarConvocatoriaCommandHandler publicarHandler,
        CerrarConvocatoriaManualCommandHandler cerrarManualHandler,
        CancelarConvocatoriaCommandHandler cancelarHandler,
        AgregarDocumentoRequeridoCommandHandler agregarDocumentoHandler,
        EditarDocumentoRequeridoCommandHandler editarDocumentoHandler,
        EliminarDocumentoRequeridoCommandHandler eliminarDocumentoHandler,
        ConsultarConvocatoriasQueryHandler consultarHandler,
        ObtenerConvocatoriaPorIdQueryHandler obtenerPorIdHandler,
        ConsultarDocumentosRequeridosQueryHandler consultarDocumentosHandler,
        OpcionesSeguridadConvocatorias opcionesSeguridad)
    {
        _crearHandler = crearHandler ?? throw new ArgumentNullException(nameof(crearHandler));
        _editarHandler = editarHandler ?? throw new ArgumentNullException(nameof(editarHandler));
        _publicarHandler = publicarHandler ?? throw new ArgumentNullException(nameof(publicarHandler));
        _cerrarManualHandler = cerrarManualHandler ?? throw new ArgumentNullException(nameof(cerrarManualHandler));
        _cancelarHandler = cancelarHandler ?? throw new ArgumentNullException(nameof(cancelarHandler));
        _agregarDocumentoHandler = agregarDocumentoHandler ?? throw new ArgumentNullException(nameof(agregarDocumentoHandler));
        _editarDocumentoHandler = editarDocumentoHandler ?? throw new ArgumentNullException(nameof(editarDocumentoHandler));
        _eliminarDocumentoHandler = eliminarDocumentoHandler ?? throw new ArgumentNullException(nameof(eliminarDocumentoHandler));
        _consultarHandler = consultarHandler ?? throw new ArgumentNullException(nameof(consultarHandler));
        _obtenerPorIdHandler = obtenerPorIdHandler ?? throw new ArgumentNullException(nameof(obtenerPorIdHandler));
        _consultarDocumentosHandler = consultarDocumentosHandler ?? throw new ArgumentNullException(nameof(consultarDocumentosHandler));
        _opcionesSeguridad = opcionesSeguridad ?? throw new ArgumentNullException(nameof(opcionesSeguridad));
    }

    [HttpPost]
    [Authorize(Policy = PermisosConvocatoria.Crear)]
    [ProducesResponseType(typeof(ConvocatoriaDetalleDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<ConvocatoriaDetalleDto>> Crear(
        [FromBody] CrearConvocatoriaRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        AsegurarSegundoFactor();

        var comando = new CrearConvocatoriaBorradorCommand(
            request.ProgramaBecaId,
            request.PeriodoAcademicoId,
            request.Codigo,
            request.Nombre,
            request.FechaApertura,
            request.FechaCierre,
            request.FechaLimiteSubsanacionDocumentos,
            request.FechaInicioEvaluacion,
            request.FechaCierreEvaluacion,
            request.RequiereRevisionDocumentalPrevia,
            request.CuposAsignados,
            request.CriteriosElegibilidad,
            ResolverActorId(),
            EsAccesoGlobal(User),
            ExtraerProgramasAutorizados(User));

        var resultado = await _crearHandler.HandleAsync(comando, cancellationToken);

        return CreatedAtAction(nameof(ObtenerPorId), new { convocatoriaId = resultado.Id }, resultado);
    }

    [HttpGet]
    [Authorize(Policy = PermisosConvocatoria.Leer)]
    [ProducesResponseType(typeof(PaginadoResponse<ConvocatoriaResumenDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PaginadoResponse<ConvocatoriaResumenDto>>> Consultar(
        [FromQuery] int pagina = 1,
        [FromQuery] int tamanoPagina = 20,
        [FromQuery] string? estado = null,
        [FromQuery] Guid? programaBecaId = null,
        [FromQuery] string? busqueda = null,
        CancellationToken cancellationToken = default)
    {
        var query = new ConsultarConvocatoriasQuery(
            pagina,
            tamanoPagina,
            estado,
            programaBecaId,
            busqueda,
            EsAccesoGlobal(User),
            ExtraerProgramasAutorizados(User));

        var resultado = await _consultarHandler.HandleAsync(query, cancellationToken);
        return Ok(resultado);
    }

    [HttpGet("{convocatoriaId:guid}")]
    [Authorize(Policy = PermisosConvocatoria.Leer)]
    [ProducesResponseType(typeof(ConvocatoriaDetalleDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ConvocatoriaDetalleDto>> ObtenerPorId(
        Guid convocatoriaId,
        CancellationToken cancellationToken = default)
    {
        var resultado = await _obtenerPorIdHandler.HandleAsync(
            new ObtenerConvocatoriaPorIdQuery(
                convocatoriaId,
                EsAccesoGlobal(User),
                ExtraerProgramasAutorizados(User)),
            cancellationToken);

        return Ok(resultado);
    }

    [HttpPut("{convocatoriaId:guid}")]
    [Authorize(Policy = PermisosConvocatoria.Editar)]
    [ProducesResponseType(typeof(ConvocatoriaDetalleDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<ConvocatoriaDetalleDto>> Editar(
        Guid convocatoriaId,
        [FromBody] EditarConvocatoriaRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        AsegurarSegundoFactor();

        var comando = new EditarConvocatoriaBorradorCommand(
            convocatoriaId,
            request.PeriodoAcademicoId,
            request.Nombre,
            request.FechaApertura,
            request.FechaCierre,
            request.FechaLimiteSubsanacionDocumentos,
            request.FechaInicioEvaluacion,
            request.FechaCierreEvaluacion,
            request.RequiereRevisionDocumentalPrevia,
            request.CuposAsignados,
            request.CriteriosElegibilidad,
            ResolverActorId(),
            request.VersionEsperada,
            EsAccesoGlobal(User),
            ExtraerProgramasAutorizados(User));

        var resultado = await _editarHandler.HandleAsync(comando, cancellationToken);
        return Ok(resultado);
    }

    [HttpPost("{convocatoriaId:guid}/publicar")]
    [Authorize(Policy = PermisosConvocatoria.Publicar)]
    [ProducesResponseType(typeof(ConvocatoriaDetalleDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<ConvocatoriaDetalleDto>> Publicar(
        Guid convocatoriaId,
        [FromBody] PublicarConvocatoriaRequest? request = null,
        CancellationToken cancellationToken = default)
    {
        AsegurarSegundoFactor();

        var comando = new PublicarConvocatoriaCommand(
            convocatoriaId,
            ResolverActorId(),
            request?.VersionEsperada,
            EsAccesoGlobal(User),
            ExtraerProgramasAutorizados(User));

        var resultado = await _publicarHandler.HandleAsync(comando, cancellationToken);
        return Ok(resultado);
    }

    [HttpPost("{convocatoriaId:guid}/cerrar")]
    [Authorize(Policy = PermisosConvocatoria.Cerrar)]
    [ProducesResponseType(typeof(ConvocatoriaDetalleDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ConvocatoriaDetalleDto>> Cerrar(
        Guid convocatoriaId,
        [FromBody] CerrarConvocatoriaRequest? request = null,
        CancellationToken cancellationToken = default)
    {
        AsegurarSegundoFactor();

        var comando = new CerrarConvocatoriaManualCommand(
            convocatoriaId,
            ResolverActorId(),
            request?.VersionEsperada,
            EsAccesoGlobal(User),
            ExtraerProgramasAutorizados(User));

        var resultado = await _cerrarManualHandler.HandleAsync(comando, cancellationToken);
        return Ok(resultado);
    }

    [HttpPost("{convocatoriaId:guid}/cancelar")]
    [Authorize(Policy = PermisosConvocatoria.Cerrar)]
    [ProducesResponseType(typeof(ConvocatoriaDetalleDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ConvocatoriaDetalleDto>> Cancelar(
        Guid convocatoriaId,
        [FromBody] CancelarConvocatoriaRequest? request = null,
        CancellationToken cancellationToken = default)
    {
        AsegurarSegundoFactor();

        var comando = new CancelarConvocatoriaCommand(
            convocatoriaId,
            ResolverActorId(),
            request?.Motivo,
            request?.VersionEsperada,
            EsAccesoGlobal(User),
            ExtraerProgramasAutorizados(User));

        var resultado = await _cancelarHandler.HandleAsync(comando, cancellationToken);
        return Ok(resultado);
    }

    [HttpGet("{convocatoriaId:guid}/documentos-requeridos")]
    [Authorize(Policy = PermisosConvocatoria.Leer)]
    [ProducesResponseType(typeof(IReadOnlyList<DocumentoRequeridoDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<DocumentoRequeridoDto>>> ConsultarDocumentosRequeridos(
        Guid convocatoriaId,
        CancellationToken cancellationToken = default)
    {
        var resultado = await _consultarDocumentosHandler.HandleAsync(
            new ConsultarDocumentosRequeridosQuery(
                convocatoriaId,
                EsAccesoGlobal(User),
                ExtraerProgramasAutorizados(User)),
            cancellationToken);

        return Ok(resultado);
    }

    [HttpPost("{convocatoriaId:guid}/documentos-requeridos")]
    [Authorize(Policy = PermisosConvocatoria.Editar)]
    [ProducesResponseType(typeof(DocumentoRequeridoDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<DocumentoRequeridoDto>> AgregarDocumentoRequerido(
        Guid convocatoriaId,
        [FromBody] AgregarDocumentoRequeridoRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        AsegurarSegundoFactor();

        var comando = new AgregarDocumentoRequeridoCommand(
            convocatoriaId,
            request.TipoDocumento,
            request.Nombre,
            request.Descripcion,
            request.Obligatorio,
            request.TiposMimePermitidos,
            request.TamanioMaximoMb,
            ResolverActorId(),
            request.VersionEsperada,
            EsAccesoGlobal(User),
            ExtraerProgramasAutorizados(User));

        var resultado = await _agregarDocumentoHandler.HandleAsync(comando, cancellationToken);

        return CreatedAtAction(
            nameof(ConsultarDocumentosRequeridos),
            new { convocatoriaId },
            resultado);
    }

    [HttpPut("{convocatoriaId:guid}/documentos-requeridos/{documentoId:guid}")]
    [Authorize(Policy = PermisosConvocatoria.Editar)]
    [ProducesResponseType(typeof(DocumentoRequeridoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<DocumentoRequeridoDto>> EditarDocumentoRequerido(
        Guid convocatoriaId,
        Guid documentoId,
        [FromBody] EditarDocumentoRequeridoRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        AsegurarSegundoFactor();

        var comando = new EditarDocumentoRequeridoCommand(
            convocatoriaId,
            documentoId,
            request.TipoDocumento,
            request.Nombre,
            request.Descripcion,
            request.Obligatorio,
            request.TiposMimePermitidos,
            request.TamanioMaximoMb,
            ResolverActorId(),
            request.VersionEsperada,
            EsAccesoGlobal(User),
            ExtraerProgramasAutorizados(User));

        var resultado = await _editarDocumentoHandler.HandleAsync(comando, cancellationToken);
        return Ok(resultado);
    }

    [HttpDelete("{convocatoriaId:guid}/documentos-requeridos/{documentoId:guid}")]
    [Authorize(Policy = PermisosConvocatoria.Editar)]
    [ProducesResponseType(typeof(ConvocatoriaDetalleDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ConvocatoriaDetalleDto>> EliminarDocumentoRequerido(
        Guid convocatoriaId,
        Guid documentoId,
        [FromQuery] int? versionEsperada = null,
        CancellationToken cancellationToken = default)
    {
        AsegurarSegundoFactor();

        var comando = new EliminarDocumentoRequeridoCommand(
            convocatoriaId,
            documentoId,
            ResolverActorId(),
            versionEsperada,
            EsAccesoGlobal(User),
            ExtraerProgramasAutorizados(User));

        var resultado = await _eliminarDocumentoHandler.HandleAsync(comando, cancellationToken);
        return Ok(resultado);
    }

    private void AsegurarSegundoFactor()
    {
        if (_opcionesSeguridad.Validar2FaEnMutaciones && !TieneSegundoFactorActivo(User))
        {
            throw new SegundoFactorRequeridoException();
        }
    }

    private Guid ResolverActorId()
    {
        var sub = User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (Guid.TryParse(sub, out var parsed) && parsed != Guid.Empty)
        {
            return parsed;
        }

        throw new ActorNoAutenticadoException();
    }

    private static bool EsAccesoGlobal(ClaimsPrincipal usuario)
    {
        if (_rolesAccesoGlobal.Any(usuario.IsInRole))
        {
            return true;
        }

        var rolesClaims = usuario.FindAll("roles")
            .Concat(usuario.FindAll(ClaimTypes.Role))
            .SelectMany(c => ExtraerValoresClaim(c.Value));

        return rolesClaims.Any(r =>
            _rolesAccesoGlobal.Contains(r.ToUpperInvariant(), StringComparer.Ordinal));
    }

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
}

public sealed record CrearConvocatoriaRequest(
    Guid ProgramaBecaId,
    string PeriodoAcademicoId,
    string Codigo,
    string Nombre,
    DateOnly FechaApertura,
    DateOnly FechaCierre,
    DateOnly FechaLimiteSubsanacionDocumentos,
    DateOnly FechaInicioEvaluacion,
    DateOnly FechaCierreEvaluacion,
    bool RequiereRevisionDocumentalPrevia,
    int CuposAsignados,
    CriteriosElegibilidadCicloDto CriteriosElegibilidad,
    Guid? UsuarioCreacionId = null);

public sealed record EditarConvocatoriaRequest(
    string PeriodoAcademicoId,
    string Nombre,
    DateOnly FechaApertura,
    DateOnly FechaCierre,
    DateOnly FechaLimiteSubsanacionDocumentos,
    DateOnly FechaInicioEvaluacion,
    DateOnly FechaCierreEvaluacion,
    bool RequiereRevisionDocumentalPrevia,
    int CuposAsignados,
    CriteriosElegibilidadCicloDto CriteriosElegibilidad,
    Guid? UsuarioModificacionId = null,
    int? VersionEsperada = null);

public sealed record PublicarConvocatoriaRequest(
    Guid? UsuarioModificacionId = null,
    int? VersionEsperada = null);

public sealed record CerrarConvocatoriaRequest(
    int? VersionEsperada = null);

public sealed record CancelarConvocatoriaRequest(
    string? Motivo = null,
    int? VersionEsperada = null);

public sealed record AgregarDocumentoRequeridoRequest(
    string TipoDocumento,
    string Nombre,
    string? Descripcion,
    bool Obligatorio,
    IReadOnlyList<string> TiposMimePermitidos,
    int TamanioMaximoMb,
    Guid? UsuarioModificacionId = null,
    int? VersionEsperada = null);

public sealed record EditarDocumentoRequeridoRequest(
    string TipoDocumento,
    string Nombre,
    string? Descripcion,
    bool Obligatorio,
    IReadOnlyList<string> TiposMimePermitidos,
    int TamanioMaximoMb,
    Guid? UsuarioModificacionId = null,
    int? VersionEsperada = null);
