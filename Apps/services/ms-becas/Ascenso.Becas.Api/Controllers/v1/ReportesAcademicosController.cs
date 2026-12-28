using System.Security.Cryptography;
using Ascenso.Becas.Api.Seguridad;
using Ascenso.Becas.Application.Despacho;
using Ascenso.Becas.Application.Excepciones;
using Ascenso.Becas.Application.Otorgamiento.Dtos;
using Ascenso.Becas.Application.Otorgamiento.Puertos;
using Ascenso.Becas.Application.SeguimientoAcademico.Comandos.AplicarConsecuenciaPermanencia;
using Ascenso.Becas.Application.SeguimientoAcademico.Comandos.ConfirmarEvaluacionPermanencia;
using Ascenso.Becas.Application.SeguimientoAcademico.Comandos.EvaluarPermanencia;
using Ascenso.Becas.Application.SeguimientoAcademico.Comandos.RegistrarReporteAcademico;
using Ascenso.Becas.Application.SeguimientoAcademico.Consultas.ListarReportesAcademicos;
using Ascenso.Becas.Application.SeguimientoAcademico.Consultas.ObtenerEvaluacionPermanencia;
using Ascenso.Becas.Application.SeguimientoAcademico.Consultas.ObtenerReporteAcademico;
using Ascenso.Becas.Application.SeguimientoAcademico.Dtos;
using Ascenso.Becas.Domain.Enums;
using Ascenso.Becas.Domain.Ports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Ascenso.Becas.Api.Controllers.v1;

/// <summary>Entrega y evaluación de reportes académicos por periodo.</summary>
[ApiController]
[Authorize]
[Route("api/v1/becas/{becaId:guid}/reportes-academicos")]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
public sealed class ReportesAcademicosController : ControllerBase
{
    private const int TamanioMaximoPdf = 5 * 1024 * 1024;
    private readonly ICommandDispatcher _comandos;
    private readonly IQueryDispatcher _consultas;
    private readonly IConsultasBeca _becas;
    private readonly IReporteAcademicoRepository _reportes;
    private readonly IAlmacenamientoArchivos _archivos;
    private readonly IAuthorizationService _autorizacion;
    private readonly IUniversidadBecaAutorizacion _universidades;
    private readonly AutorizacionOptions _opcionesAutorizacion;

    public ReportesAcademicosController(
        ICommandDispatcher comandos, IQueryDispatcher consultas,
        IConsultasBeca becas, IReporteAcademicoRepository reportes,
        IAlmacenamientoArchivos archivos, IAuthorizationService autorizacion,
        IUniversidadBecaAutorizacion universidades,
        IOptions<AutorizacionOptions> opcionesAutorizacion)
    {
        _comandos = comandos ?? throw new ArgumentNullException(nameof(comandos));
        _consultas = consultas ?? throw new ArgumentNullException(nameof(consultas));
        _becas = becas ?? throw new ArgumentNullException(nameof(becas));
        _reportes = reportes ?? throw new ArgumentNullException(nameof(reportes));
        _archivos = archivos ?? throw new ArgumentNullException(nameof(archivos));
        _autorizacion = autorizacion ?? throw new ArgumentNullException(nameof(autorizacion));
        _universidades = universidades ?? throw new ArgumentNullException(nameof(universidades));
        _opcionesAutorizacion = (opcionesAutorizacion
            ?? throw new ArgumentNullException(nameof(opcionesAutorizacion))).Value;
    }

    /// <summary>
    /// Lista de forma paginada y filtrada los reportes académicos visibles según el rol y alcance.
    /// </summary>
    [HttpGet("/api/v1/becas/reportes-academicos")]
    [Authorize(Roles = PoliticasSeguridad.RolBecario + ","
        + PoliticasSeguridad.RolCoordinadorPrograma + ","
        + PoliticasSeguridad.RolDireccion + ","
        + PoliticasSeguridad.RolEnlaceUniversidad)]
    [ProducesResponseType(typeof(PaginadoDto<ReporteAcademicoResumenDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PaginadoDto<ReporteAcademicoResumenDto>>> ListarTransversal(
        [FromQuery] string? busqueda = null,
        [FromQuery] string? estado = null,
        [FromQuery] Guid? programaBecaId = null,
        [FromQuery] Guid? periodoAcademicoId = null,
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
            ListarReportesAcademicosQuery,
            PaginadoDto<ReporteAcademicoResumenDto>>(
            new ListarReportesAcademicosQuery(
                busqueda,
                estado,
                programaBecaId,
                periodoAcademicoId,
                becaId,
                alcance.PostulanteEstudianteId,
                alcance.ProgramasPermitidos,
                pagina,
                tamanoPagina),
            cancellationToken);

        var itemsConUrl = new List<ReporteAcademicoResumenDto>(resultado.Items.Count);
        foreach (var item in resultado.Items)
        {
            var urlResuelta = await ResolvedorUrlLecturaSegura.ResolverAsync(
                _archivos,
                item.UrlComprobanteNotasFirebase,
                cancellationToken);
            itemsConUrl.Add(item with { UrlComprobanteNotasFirebase = urlResuelta });
        }

        return Ok(resultado with { Items = itemsConUrl });
    }

    [HttpGet("/api/v1/becas/reportes-academicos/destino")]
    [Authorize(Roles = PoliticasSeguridad.RolEnlaceUniversidad)]
    [ProducesResponseType(typeof(DestinoReporteAcademicoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<DestinoReporteAcademicoDto>> ResolverDestino(
        [FromQuery] string codigoBeca, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(codigoBeca) || codigoBeca.Trim().Length > 20)
            throw new SolicitudInvalidaException("El código de beca debe tener entre 1 y 20 caracteres.");

        var destino = await _becas.ObtenerDestinoReporteAsync(codigoBeca.Trim(), cancellationToken);
        if (destino is null || !await _universidades.PuedeEntregarAsync(User, destino.ProgramaBecaId,
                destino.UniversidadAliadaId, cancellationToken))
            throw new OperacionNoPermitidaException("No se pudo verificar la beca para esta universidad.");

        return Ok(destino);
    }

    [HttpPost]
    [Authorize(Roles = PoliticasSeguridad.RolBecario + "," + PoliticasSeguridad.RolEnlaceUniversidad)]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(ReporteAcademicoDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<ReporteAcademicoDto>> Registrar(
        Guid becaId, [FromForm] RegistrarReporteRequest solicitud,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(solicitud);
        var recurso = await ObtenerRecursoBecaAsync(becaId, cancellationToken);
        var fuente = await AutorizarEntregaAsync(recurso,
            solicitud.UniversidadAliadaId, cancellationToken);
        var notas = await ValidarPdfAsync(solicitud.Archivo, solicitud.HashSha256, cancellationToken);
        if (solicitud.ArchivoServicio is not null
            && (solicitud.HorasServicioCumplidas is not > 0
                || !string.IsNullOrWhiteSpace(solicitud.UrlComprobanteServicio)))
            throw new SolicitudInvalidaException(
                "El archivo de servicio requiere horas positivas y no admite otra referencia.");
        if (solicitud.HorasServicioCumplidas is > 0 && solicitud.ArchivoServicio is null
            && string.IsNullOrWhiteSpace(solicitud.UrlComprobanteServicio))
            throw new SolicitudInvalidaException("Falta el comprobante de las horas de servicio.");
        var servicio = solicitud.ArchivoServicio is null ? null : await ValidarPdfAsync(
            solicitud.ArchivoServicio, solicitud.HashComprobanteServicioSha256, cancellationToken);

        var almacenado = await SubirPdfAsync(becaId, notas, cancellationToken);
        ArchivoAlmacenado? constancia = null;
        try
        {
            if (servicio is not null)
                constancia = await SubirPdfAsync(becaId, servicio, cancellationToken);
            var resultado = await _comandos.EnviarAsync<
                RegistrarReporteAcademicoCommand, ReporteAcademicoDto>(
                new RegistrarReporteAcademicoCommand(becaId,
                    solicitud.PeriodoAcademicoId, solicitud.PromedioPeriodo,
                    solicitud.MateriasAprobadas, solicitud.MateriasReprobadas,
                    solicitud.MateriasCursando, solicitud.CreditosAprobados,
                    solicitud.EstadoMatricula, almacenado.Url, almacenado.HashSha256,
                    notas.Length, "application/pdf", fuente,
                    solicitud.UniversidadAliadaId, solicitud.HorasServicioCumplidas,
                    constancia?.Url ?? solicitud.UrlComprobanteServicio,
                    constancia?.HashSha256 ?? solicitud.HashComprobanteServicioSha256), cancellationToken);
            return StatusCode(StatusCodes.Status201Created, resultado);
        }
        catch
        {
            if (constancia is not null)
                await EliminarArchivoSilenciosoAsync(constancia.Url);
            await EliminarArchivoSilenciosoAsync(almacenado.Url);
            throw;
        }
    }

    private static async Task<byte[]> ValidarPdfAsync(
        IFormFile? archivo, string? hash, CancellationToken cancellationToken)
    {
        if (archivo is null || archivo.Length is <= 0 or > TamanioMaximoPdf
            || !string.Equals(archivo.ContentType, "application/pdf", StringComparison.OrdinalIgnoreCase)
            || !string.Equals(Path.GetExtension(archivo.FileName), ".pdf", StringComparison.OrdinalIgnoreCase))
            throw new SolicitudInvalidaException("El comprobante debe ser un PDF de hasta 5 MB.");

        await using var memoria = new MemoryStream((int)archivo.Length);
        await archivo.CopyToAsync(memoria, cancellationToken);
        var contenido = memoria.ToArray();
        if (contenido.Length is <= 0 or > TamanioMaximoPdf
            || !contenido.AsSpan().StartsWith("%PDF-"u8))
            throw new SolicitudInvalidaException("El contenido no corresponde a un PDF válido.");
        if (!string.Equals(hash, Convert.ToHexString(SHA256.HashData(contenido)), StringComparison.OrdinalIgnoreCase))
            throw new SolicitudInvalidaException("El hash SHA-256 del PDF no coincide.");
        return contenido;
    }

    private async Task<ArchivoAlmacenado> SubirPdfAsync(
        Guid becaId, byte[] contenido, CancellationToken cancellationToken)
    {
        ArchivoAlmacenado almacenado;
        try
        {
            await using var flujo = new MemoryStream(contenido, writable: false);
            almacenado = await _archivos.SubirAsync(flujo, "application/pdf",
                $"becas/{becaId:N}/reportes-academicos/{Guid.CreateVersion7():N}.pdf",
                cancellationToken);
        }
        catch (Exception excepcion) when (!cancellationToken.IsCancellationRequested)
        {
            throw new DependenciaNoDisponibleException("almacenamiento", excepcion);
        }

        if (string.IsNullOrWhiteSpace(almacenado.Url)
            || almacenado.TamanioBytes != contenido.Length
            || !string.Equals(almacenado.HashSha256, Convert.ToHexString(SHA256.HashData(contenido)),
                StringComparison.OrdinalIgnoreCase))
        {
            await EliminarArchivoSilenciosoAsync(almacenado.Url);
            throw new DependenciaNoDisponibleException("almacenamiento");
        }
        return almacenado;
    }

    [HttpPost("{reporteId:guid}/evaluaciones")]
    [Authorize(Roles = PoliticasSeguridad.RolCoordinadorPrograma)]
    [Authorize(Policy = PoliticasSeguridad.Requiere2FA)]
    [ProducesResponseType(typeof(EvaluacionPermanenciaDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<EvaluacionPermanenciaDto>> Evaluar(
        Guid becaId, Guid reporteId, CancellationToken cancellationToken = default)
    {
        await AutorizarCoordinadorAsync(becaId, reporteId, cancellationToken);
        var resultado = await _comandos.EnviarAsync<
            EvaluarPermanenciaCommand, EvaluacionPermanenciaDto>(
            new EvaluarPermanenciaCommand(reporteId), cancellationToken);
        return Ok(resultado);
    }

    [HttpPost("{reporteId:guid}/consecuencia")]
    [Authorize(Roles = PoliticasSeguridad.RolCoordinadorPrograma)]
    [Authorize(Policy = PoliticasSeguridad.Requiere2FA)]
    [ProducesResponseType(typeof(EvaluacionPermanenciaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<EvaluacionPermanenciaDto>> AplicarConsecuencia(
        Guid becaId, Guid reporteId, [FromBody] AplicarConsecuenciaRequest solicitud,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(solicitud);
        await AutorizarCoordinadorAsync(becaId, reporteId, cancellationToken);
        var resultado = await _comandos.EnviarAsync<
            AplicarConsecuenciaPermanenciaCommand, EvaluacionPermanenciaDto>(
            new AplicarConsecuenciaPermanenciaCommand(reporteId, solicitud.CodigoOtp),
            cancellationToken);
        return Ok(resultado);
    }

    [HttpPost("{reporteId:guid}/evaluaciones/confirmacion")]
    [Authorize(Roles = PoliticasSeguridad.RolCoordinadorPrograma)]
    [Authorize(Policy = PoliticasSeguridad.Requiere2FA)]
    [ProducesResponseType(typeof(EvaluacionPermanenciaDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<EvaluacionPermanenciaDto>> ConfirmarEvaluacion(
        Guid becaId, Guid reporteId, [FromBody] ConfirmarEvaluacionRequest solicitud,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(solicitud);
        await AutorizarCoordinadorAsync(becaId, reporteId, cancellationToken);
        var resultado = await _comandos.EnviarAsync<
            ConfirmarEvaluacionPermanenciaCommand, EvaluacionPermanenciaDto>(
            new ConfirmarEvaluacionPermanenciaCommand(reporteId,
                solicitud.Confirmar, solicitud.MotivoDecision,
                solicitud.SiguientePasoBecario), cancellationToken);
        return Ok(resultado);
    }

    [HttpGet("{reporteId:guid}")]
    [ProducesResponseType(typeof(ReporteAcademicoDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ReporteAcademicoDto>> Obtener(
        Guid becaId, Guid reporteId, CancellationToken cancellationToken = default)
    {
        await AutorizarLecturaAsync(becaId, reporteId, cancellationToken);
        var reporte = await _consultas.ConsultarAsync<
            ObtenerReporteAcademicoQuery, ReporteAcademicoDto>(
            new ObtenerReporteAcademicoQuery(reporteId), cancellationToken);
        return Ok(reporte with
        {
            UrlComprobanteNotasFirebase = await ResolvedorUrlLecturaSegura.ResolverAsync(
                _archivos, reporte.UrlComprobanteNotasFirebase, cancellationToken)
        });
    }

    [HttpGet("{reporteId:guid}/evaluacion")]
    [ProducesResponseType(typeof(EvaluacionPermanenciaDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<EvaluacionPermanenciaDto>> ObtenerEvaluacion(
        Guid becaId, Guid reporteId, CancellationToken cancellationToken = default)
    {
        var reporte = await AutorizarLecturaAsync(becaId, reporteId, cancellationToken);
        var evaluacionId = reporte.Evaluacion?.Id
            ?? throw new RecursoNoEncontradoException("evaluación de permanencia", reporteId);
        var resultado = await _consultas.ConsultarAsync<
            ObtenerEvaluacionPermanenciaQuery, EvaluacionPermanenciaDto>(
            new ObtenerEvaluacionPermanenciaQuery(evaluacionId), cancellationToken);
        return Ok(resultado);
    }

    private async Task<FuenteReporte> AutorizarEntregaAsync(
        RecursoBecaDto beca, Guid universidadId, CancellationToken token)
    {
        if ((beca.UniversidadAliadaId is null || beca.UniversidadAliadaId == universidadId)
            && User.IsInRole(PoliticasSeguridad.RolBecario)
            && (await _autorizacion.AuthorizeAsync(User,
                new RecursoAutorizable(PostulanteId: beca.PostulanteEstudianteId),
                PoliticasSeguridad.PropiedadPostulante)).Succeeded)
            return FuenteReporte.Becario;

        if (User.IsInRole(PoliticasSeguridad.RolEnlaceUniversidad)
            && beca.UniversidadAliadaId == universidadId
            && await _universidades.PuedeEntregarAsync(User, beca.ProgramaBecaId, universidadId, token))
            return FuenteReporte.Universidad;

        throw new OperacionNoPermitidaException(
            "El usuario no puede entregar reportes para esta beca.");
    }

    private async Task<ReporteAcademicoDto> AutorizarLecturaAsync(
        Guid becaId, Guid reporteId, CancellationToken token)
    {
        var beca = await ObtenerRecursoBecaAsync(becaId, token);
        var reporte = await _reportes.ObtenerParaConsultaAsync(reporteId, token)
            ?? throw new RecursoNoEncontradoException("reporte académico", reporteId);
        if (reporte.BecaId != becaId)
            throw new RecursoNoEncontradoException("reporte académico", reporteId);

        var propiedad = User.IsInRole(PoliticasSeguridad.RolBecario)
            && (await _autorizacion.AuthorizeAsync(User,
                new RecursoAutorizable(PostulanteId: beca.PostulanteEstudianteId),
                PoliticasSeguridad.PropiedadPostulante)).Succeeded;
        var alcance = User.IsInRole(PoliticasSeguridad.RolCoordinadorPrograma)
            && (await _autorizacion.AuthorizeAsync(User,
                new RecursoAutorizable(ProgramaId: beca.ProgramaBecaId),
                PoliticasSeguridad.AlcancePrograma)).Succeeded;
        if (!propiedad && !alcance)
            throw new OperacionNoPermitidaException("Sin acceso al reporte académico.");

        return ReporteAcademicoDto.Desde(reporte);
    }

    private async Task AutorizarCoordinadorAsync(
        Guid becaId, Guid reporteId, CancellationToken token)
    {
        var beca = await ObtenerRecursoBecaAsync(becaId, token);
        var reporte = await _reportes.ObtenerParaConsultaAsync(reporteId, token)
            ?? throw new RecursoNoEncontradoException("reporte académico", reporteId);
        if (reporte.BecaId != becaId)
            throw new RecursoNoEncontradoException("reporte académico", reporteId);
        var alcance = await _autorizacion.AuthorizeAsync(User,
            new RecursoAutorizable(ProgramaId: beca.ProgramaBecaId),
            PoliticasSeguridad.AlcancePrograma);
        if (!alcance.Succeeded)
            throw new OperacionNoPermitidaException("Sin alcance sobre el programa de la beca.");
    }

    private async Task<RecursoBecaDto> ObtenerRecursoBecaAsync(Guid becaId, CancellationToken token)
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
            // La compensación no oculta la causa original.
        }
    }

    public sealed record RegistrarReporteRequest(
        Guid PeriodoAcademicoId, decimal PromedioPeriodo,
        int MateriasAprobadas, int MateriasReprobadas, int MateriasCursando,
        int CreditosAprobados, EstadoMatricula EstadoMatricula,
        Guid UniversidadAliadaId, IFormFile? Archivo, string? HashSha256,
        int? HorasServicioCumplidas, string? UrlComprobanteServicio,
        string? HashComprobanteServicioSha256, IFormFile? ArchivoServicio = null);

    public sealed record AplicarConsecuenciaRequest(string? CodigoOtp);

    public sealed record ConfirmarEvaluacionRequest(bool Confirmar,
        string MotivoDecision, string SiguientePasoBecario);
}
