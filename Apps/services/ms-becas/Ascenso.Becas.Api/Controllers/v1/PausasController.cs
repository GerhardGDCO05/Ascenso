using System.Security.Cryptography;
using Ascenso.Becas.Api.Seguridad;
using Ascenso.Becas.Application.Despacho;
using Ascenso.Becas.Application.Excepciones;
using Ascenso.Becas.Application.Otorgamiento.Dtos;
using Ascenso.Becas.Application.Otorgamiento.Puertos;
using Ascenso.Becas.Application.Pausas.Comandos;
using Ascenso.Becas.Application.Pausas.Consultas.ListarPausas;
using Ascenso.Becas.Application.Pausas.Dtos;
using Ascenso.Becas.Domain.Enums;
using Ascenso.Becas.Domain.Pausas.Datos;
using Ascenso.Becas.Domain.Ports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Ascenso.Becas.Api.Controllers.v1;

/// <summary>Solicitud, dictamen y reactivación académica de pausas de beca.</summary>
[ApiController]
[Authorize]
[Route("api/v1")]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
public sealed class PausasController : ControllerBase
{
    private const int TamanioMaximoPdf = 5 * 1024 * 1024;
    private readonly ICommandDispatcher _comandos;
    private readonly IQueryDispatcher _consultas;
    private readonly IConsultasBeca _becas;
    private readonly IPausaAplazamientoRepository _pausas;
    private readonly IAlmacenamientoArchivos _archivos;
    private readonly IAuthorizationService _autorizacion;
    private readonly AutorizacionOptions _opcionesAutorizacion;

    public PausasController(ICommandDispatcher comandos, IQueryDispatcher consultas,
        IConsultasBeca becas, IPausaAplazamientoRepository pausas,
        IAlmacenamientoArchivos archivos, IAuthorizationService autorizacion,
        IOptions<AutorizacionOptions> opcionesAutorizacion)
    {
        _comandos = comandos ?? throw new ArgumentNullException(nameof(comandos));
        _consultas = consultas ?? throw new ArgumentNullException(nameof(consultas));
        _becas = becas ?? throw new ArgumentNullException(nameof(becas));
        _pausas = pausas ?? throw new ArgumentNullException(nameof(pausas));
        _archivos = archivos ?? throw new ArgumentNullException(nameof(archivos));
        _autorizacion = autorizacion ?? throw new ArgumentNullException(nameof(autorizacion));
        _opcionesAutorizacion = (opcionesAutorizacion
            ?? throw new ArgumentNullException(nameof(opcionesAutorizacion))).Value;
    }

    /// <summary>
    /// Lista de forma paginada y filtrada las solicitudes de pausa y aplazamiento visibles según el rol y alcance.
    /// </summary>
    [HttpGet("pausas")]
    [Authorize(Roles = PoliticasSeguridad.RolBecario + ","
        + PoliticasSeguridad.RolCoordinadorPrograma + ","
        + PoliticasSeguridad.RolDireccion)]
    [ProducesResponseType(typeof(PaginadoDto<PausaResumenDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PaginadoDto<PausaResumenDto>>> Listar(
        [FromQuery] string? busqueda = null,
        [FromQuery] string? estado = null,
        [FromQuery] string? tipoPausa = null,
        [FromQuery] Guid? programaBecaId = null,
        [FromQuery] Guid? becaId = null,
        [FromQuery] int pagina = 1,
        [FromQuery] int tamanoPagina = 10,
        CancellationToken cancellationToken = default)
    {
        var alcance = ResolvedorAlcanceListado.ResolverBecarioOEquipo(
            User,
            _opcionesAutorizacion,
            programaBecaId);

        var resultado = await _consultas.ConsultarAsync<
            ListarPausasQuery,
            PaginadoDto<PausaResumenDto>>(
            new ListarPausasQuery(
                busqueda,
                estado,
                tipoPausa,
                programaBecaId,
                becaId,
                alcance.PostulanteEstudianteId,
                alcance.ProgramasPermitidos,
                pagina,
                tamanoPagina),
            cancellationToken);

        var itemsConUrl = new List<PausaResumenDto>(resultado.Items.Count);
        foreach (var item in resultado.Items)
        {
            var urlResuelta = await ResolvedorUrlLecturaSegura.ResolverAsync(
                _archivos,
                item.UrlSoportePdf,
                cancellationToken);
            itemsConUrl.Add(item with { UrlSoportePdf = urlResuelta });
        }

        return Ok(resultado with { Items = itemsConUrl });
    }

    [HttpPost("becas/{becaId:guid}/pausas")]
    [Authorize(Roles = PoliticasSeguridad.RolBecario)]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(PausaCreadaResponse), StatusCodes.Status201Created)]
    public async Task<ActionResult<PausaCreadaResponse>> Solicitar(Guid becaId,
        [FromForm] SolicitarPausaRequest solicitud,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(solicitud);
        var beca = await ObtenerBecaAsync(becaId, cancellationToken);
        await ExigirPropiedadAsync(beca.PostulanteEstudianteId);
        ValidarSolicitud(solicitud);

        var archivo = solicitud.Archivo!;
        byte[] contenido;
        await using (var memoria = new MemoryStream((int)archivo.Length))
        {
            await archivo.CopyToAsync(memoria, cancellationToken);
            contenido = memoria.ToArray();
        }
        if (contenido.Length is <= 0 or > TamanioMaximoPdf
            || !contenido.AsSpan().StartsWith("%PDF-"u8))
            throw new SolicitudInvalidaException("El soporte no contiene un PDF válido.");

        var hash = Convert.ToHexString(SHA256.HashData(contenido));
        if (solicitud.HashSha256?.Length != 64
            || !string.Equals(solicitud.HashSha256, hash, StringComparison.OrdinalIgnoreCase))
            throw new SolicitudInvalidaException("El hash SHA-256 del soporte no coincide.");

        ArchivoAlmacenado almacenado;
        try
        {
            await using var flujo = new MemoryStream(contenido, writable: false);
            almacenado = await _archivos.SubirAsync(flujo, "application/pdf",
                $"becas/{becaId:N}/pausas/{Guid.CreateVersion7():N}.pdf",
                cancellationToken);
        }
        catch (Exception excepcion) when (!cancellationToken.IsCancellationRequested)
        {
            throw new DependenciaNoDisponibleException("almacenamiento", excepcion);
        }

        if (string.IsNullOrWhiteSpace(almacenado.Url)
            || almacenado.TamanioBytes != contenido.Length
            || !string.Equals(almacenado.HashSha256, hash, StringComparison.OrdinalIgnoreCase))
        {
            await EliminarArchivoSilenciosoAsync(almacenado.Url);
            throw new DependenciaNoDisponibleException("almacenamiento");
        }

        try
        {
            var numero = $"PAU-{Guid.CreateVersion7():N}";
            var datos = new DatosSolicitudPausa(numero, becaId, solicitud.TipoPausa,
                solicitud.Motivo, solicitud.FechaInicio, solicitud.FechaFinEstimada,
                solicitud.DuracionPeriodosSolicitada, almacenado.Url, hash,
                contenido.Length, "application/pdf");
            var pausaId = await _comandos.EnviarAsync<SolicitarPausaCommand, Guid>(
                new SolicitarPausaCommand(datos), cancellationToken);
            return StatusCode(StatusCodes.Status201Created,
                new PausaCreadaResponse(pausaId, numero));
        }
        catch
        {
            await EliminarArchivoSilenciosoAsync(almacenado.Url);
            throw;
        }
    }

    [HttpPost("pausas/{pausaId:guid}/evaluacion")]
    [Authorize(Roles = PoliticasSeguridad.RolCoordinadorPrograma)]
    [Authorize(Policy = PoliticasSeguridad.Requiere2FA)]
    [ProducesResponseType(typeof(PausaEvaluadaResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<PausaEvaluadaResponse>> Evaluar(Guid pausaId,
        [FromBody] EvaluarPausaRequest decision,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(decision);
        await ExigirAlcanceDePausaAsync(pausaId, cancellationToken);
        if (string.IsNullOrWhiteSpace(decision.JustificacionDictamen)
            || decision.JustificacionDictamen.Trim().Length < 10
            || (decision.Aprobar && decision.FechaRevisionObligatoria is null))
            throw new SolicitudInvalidaException("El dictamen y la fecha de revisión son obligatorios.");

        var suspensionId = await _comandos.EnviarAsync<EvaluarPausaCommand, Guid>(
            new EvaluarPausaCommand(pausaId, decision.Aprobar,
                decision.JustificacionDictamen, decision.FechaRevisionObligatoria),
            cancellationToken);
        return Ok(new PausaEvaluadaResponse(pausaId, decision.Aprobar,
            decision.Aprobar ? suspensionId : null));
    }

    [HttpPost("pausas/{pausaId:guid}/reactivacion")]
    [Authorize(Roles = PoliticasSeguridad.RolCoordinadorPrograma)]
    [Authorize(Policy = PoliticasSeguridad.Requiere2FA)]
    [ProducesResponseType(typeof(PausaReactivadaResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<PausaReactivadaResponse>> Reactivar(Guid pausaId,
        [FromBody] ReactivarPausaRequest solicitud,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(solicitud);
        await ExigirAlcanceDePausaAsync(pausaId, cancellationToken);
        if (solicitud.ReporteAcademicoId == Guid.Empty
            || string.IsNullOrWhiteSpace(solicitud.Justificacion))
            throw new SolicitudInvalidaException("Se requiere el reporte académico y la justificación.");

        var suspensionId = await _comandos.EnviarAsync<ReactivarPausaCommand, Guid>(
            new ReactivarPausaCommand(pausaId, solicitud.ReporteAcademicoId,
                solicitud.Justificacion), cancellationToken);
        return Ok(new PausaReactivadaResponse(pausaId, suspensionId));
    }

    private static void ValidarSolicitud(SolicitarPausaRequest solicitud)
    {
        var archivo = solicitud.Archivo;
        if (!Enum.IsDefined(solicitud.TipoPausa)
            || string.IsNullOrWhiteSpace(solicitud.Motivo)
            || solicitud.Motivo.Trim().Length < 10
            || solicitud.FechaInicio == default
            || solicitud.FechaFinEstimada < solicitud.FechaInicio
            || solicitud.DuracionPeriodosSolicitada <= 0
            || archivo is null || archivo.Length is <= 0 or > TamanioMaximoPdf
            || !string.Equals(archivo.ContentType, "application/pdf", StringComparison.OrdinalIgnoreCase)
            || !string.Equals(Path.GetExtension(archivo.FileName), ".pdf", StringComparison.OrdinalIgnoreCase))
            throw new SolicitudInvalidaException("La solicitud o el PDF de soporte son inválidos.");
    }

    private async Task ExigirAlcanceDePausaAsync(Guid pausaId, CancellationToken token)
    {
        var pausa = await _pausas.ObtenerParaConsultaAsync(pausaId, token)
            ?? throw new RecursoNoEncontradoException("pausa", pausaId);
        var beca = await ObtenerBecaAsync(pausa.BecaId, token);
        var resultado = await _autorizacion.AuthorizeAsync(User,
            new RecursoAutorizable(ProgramaId: beca.ProgramaBecaId),
            PoliticasSeguridad.AlcancePrograma);
        if (!resultado.Succeeded)
            throw new OperacionNoPermitidaException(
                "Sin alcance sobre el programa de la pausa.");
    }

    private async Task ExigirPropiedadAsync(Guid postulanteId)
    {
        var resultado = await _autorizacion.AuthorizeAsync(User,
            new RecursoAutorizable(PostulanteId: postulanteId),
            PoliticasSeguridad.PropiedadPostulante);
        if (!resultado.Succeeded)
            throw new OperacionNoPermitidaException("El usuario no es dueño de la beca.");
    }

    private async Task<Ascenso.Becas.Application.Otorgamiento.Dtos.RecursoBecaDto> ObtenerBecaAsync(
        Guid becaId, CancellationToken token)
        => await _becas.ObtenerRecursoBecaAsync(becaId, token)
            ?? throw new RecursoNoEncontradoException("beca", becaId);

    private async Task EliminarArchivoSilenciosoAsync(string referencia)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(referencia))
                await _archivos.EliminarAsync(referencia, CancellationToken.None);
        }
        catch
        {
            // La compensación no debe ocultar la causa original.
        }
    }

    public sealed record SolicitarPausaRequest(TipoPausa TipoPausa, string Motivo,
        DateOnly FechaInicio, DateOnly FechaFinEstimada,
        int DuracionPeriodosSolicitada, IFormFile? Archivo, string? HashSha256);

    public sealed record EvaluarPausaRequest(bool Aprobar, string JustificacionDictamen,
        DateOnly? FechaRevisionObligatoria);

    public sealed record ReactivarPausaRequest(Guid ReporteAcademicoId,
        string Justificacion);

    public sealed record PausaCreadaResponse(Guid PausaId, string NumeroSolicitud);

    public sealed record PausaEvaluadaResponse(Guid PausaId, bool Aprobada,
        Guid? SuspensionDesembolsoId);

    public sealed record PausaReactivadaResponse(Guid PausaId,
        Guid SuspensionDesembolsoId);
}
