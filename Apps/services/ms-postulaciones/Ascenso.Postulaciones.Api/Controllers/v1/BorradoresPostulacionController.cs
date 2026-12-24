using Ascenso.Postulaciones.Application.Borradores.Comandos.CargarDocumentoBorrador;
using Ascenso.Postulaciones.Application.Borradores.Comandos.DescartarBorrador;
using Ascenso.Postulaciones.Application.Borradores.Comandos.EliminarDocumentoBorrador;
using Ascenso.Postulaciones.Application.Borradores.Comandos.IniciarORetomarBorrador;
using Ascenso.Postulaciones.Application.Borradores.Consultas.ListarMisBorradores;
using Ascenso.Postulaciones.Application.Borradores.Consultas.ObtenerMiBorrador;
using Ascenso.Postulaciones.Application.Borradores.Consultas.ObtenerPrevisualizacionDocumento;
using Ascenso.Postulaciones.Application.Borradores.Consultas.ObtenerResumenPrevioEnvio;
using Ascenso.Postulaciones.Application.Borradores.DTOs;
using Ascenso.Postulaciones.Application.Postulaciones.Comandos.EnviarPostulacion;
using Ascenso.Postulaciones.Application.Postulaciones.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Postulaciones.Api.Controllers.v1;

public sealed record IniciarORetomarBorradorRequest(Guid ConvocatoriaId);

public sealed record CargarDocumentoBorradorRequest(IFormFile Archivo);

[ApiController]
[Authorize]
[Route("api/v1/borradores-postulacion")]
public sealed class BorradoresPostulacionController : ControllerBase
{
    private readonly IniciarORetomarBorradorCommandHandler _iniciarHandler;
    private readonly ListarMisBorradoresQueryHandler _listarMiosHandler;
    private readonly ObtenerMiBorradorQueryHandler _obtenerMioHandler;
    private readonly CargarDocumentoBorradorCommandHandler _cargarDocumentoHandler;
    private readonly EliminarDocumentoBorradorCommandHandler _eliminarDocumentoHandler;
    private readonly DescartarBorradorCommandHandler _descartarHandler;
    private readonly ObtenerPrevisualizacionDocumentoQueryHandler _previsualizarDocumentoHandler;
    private readonly ObtenerResumenPrevioEnvioQueryHandler _resumenEnvioHandler;
    private readonly EnviarPostulacionCommandHandler _enviarPostulacionHandler;

    public BorradoresPostulacionController(
        IniciarORetomarBorradorCommandHandler iniciarHandler,
        ListarMisBorradoresQueryHandler listarMiosHandler,
        ObtenerMiBorradorQueryHandler obtenerMioHandler,
        CargarDocumentoBorradorCommandHandler cargarDocumentoHandler,
        EliminarDocumentoBorradorCommandHandler eliminarDocumentoHandler,
        DescartarBorradorCommandHandler descartarHandler,
        ObtenerPrevisualizacionDocumentoQueryHandler previsualizarDocumentoHandler,
        ObtenerResumenPrevioEnvioQueryHandler resumenEnvioHandler,
        EnviarPostulacionCommandHandler enviarPostulacionHandler)
    {
        _iniciarHandler = iniciarHandler
            ?? throw new ArgumentNullException(nameof(iniciarHandler));
        _listarMiosHandler = listarMiosHandler
            ?? throw new ArgumentNullException(nameof(listarMiosHandler));
        _obtenerMioHandler = obtenerMioHandler
            ?? throw new ArgumentNullException(nameof(obtenerMioHandler));
        _cargarDocumentoHandler = cargarDocumentoHandler
            ?? throw new ArgumentNullException(nameof(cargarDocumentoHandler));
        _eliminarDocumentoHandler = eliminarDocumentoHandler
            ?? throw new ArgumentNullException(nameof(eliminarDocumentoHandler));
        _descartarHandler = descartarHandler
            ?? throw new ArgumentNullException(nameof(descartarHandler));
        _previsualizarDocumentoHandler = previsualizarDocumentoHandler
            ?? throw new ArgumentNullException(nameof(previsualizarDocumentoHandler));
        _resumenEnvioHandler = resumenEnvioHandler
            ?? throw new ArgumentNullException(nameof(resumenEnvioHandler));
        _enviarPostulacionHandler = enviarPostulacionHandler
            ?? throw new ArgumentNullException(nameof(enviarPostulacionHandler));
    }

    [HttpPost]
    [ProducesResponseType(typeof(BorradorPostulacionDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(BorradorPostulacionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<BorradorPostulacionDto>> IniciarORetomar(
        [FromBody] IniciarORetomarBorradorRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var resultado = await _iniciarHandler.HandleAsync(
            new IniciarORetomarBorradorCommand(request.ConvocatoriaId),
            cancellationToken);

        if (resultado.EsNuevo)
        {
            return CreatedAtAction(
                nameof(ObtenerPorId),
                new { borradorId = resultado.Borrador.Id },
                resultado.Borrador);
        }

        return Ok(resultado.Borrador);
    }

    [HttpGet("mios")]
    [ProducesResponseType(typeof(IReadOnlyList<BorradorPostulacionResumenDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IReadOnlyList<BorradorPostulacionResumenDto>>> ListarMios(
        CancellationToken cancellationToken = default)
    {
        var resultado = await _listarMiosHandler.HandleAsync(
            new ListarMisBorradoresQuery(),
            cancellationToken);

        return Ok(resultado);
    }

    [HttpGet("{borradorId:guid}")]
    [ProducesResponseType(typeof(BorradorPostulacionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<BorradorPostulacionDto>> ObtenerPorId(
        Guid borradorId,
        CancellationToken cancellationToken = default)
    {
        var resultado = await _obtenerMioHandler.HandleAsync(
            new ObtenerMiBorradorQuery(borradorId),
            cancellationToken);

        return Ok(resultado);
    }

    [HttpPut("{borradorId:guid}/documentos/{documentoRequeridoId:guid}")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(10_485_760)]
    [RequestFormLimits(MultipartBodyLengthLimit = 10_485_760)]
    [ProducesResponseType(typeof(DocumentoSoporteBorradorDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<DocumentoSoporteBorradorDto>> CargarDocumento(
        Guid borradorId,
        Guid documentoRequeridoId,
        [FromForm] CargarDocumentoBorradorRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Archivo);

        await using var flujo = request.Archivo.OpenReadStream();
        var resultado = await _cargarDocumentoHandler.HandleAsync(
            new CargarDocumentoBorradorCommand(
                borradorId,
                documentoRequeridoId,
                request.Archivo.FileName,
                request.Archivo.ContentType ?? string.Empty,
                flujo),
            cancellationToken);

        return Ok(resultado);
    }

    [HttpDelete("{borradorId:guid}/documentos/{documentoRequeridoId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> EliminarDocumento(
        Guid borradorId,
        Guid documentoRequeridoId,
        CancellationToken cancellationToken = default)
    {
        await _eliminarDocumentoHandler.HandleAsync(
            new EliminarDocumentoBorradorCommand(borradorId, documentoRequeridoId),
            cancellationToken);

        return NoContent();
    }

    [HttpDelete("{borradorId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Descartar(
        Guid borradorId,
        [FromQuery] int? versionEsperada = null,
        CancellationToken cancellationToken = default)
    {
        await _descartarHandler.HandleAsync(
            new DescartarBorradorCommand(borradorId, versionEsperada),
            cancellationToken);

        return NoContent();
    }

    [HttpGet("{borradorId:guid}/documentos/{documentoRequeridoId:guid}/previsualizacion")]
    [ProducesResponseType(typeof(UrlPrevisualizacionDocumentoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<UrlPrevisualizacionDocumentoDto>> ObtenerPrevisualizacionDocumento(
        Guid borradorId,
        Guid documentoRequeridoId,
        CancellationToken cancellationToken = default)
    {
        var resultado = await _previsualizarDocumentoHandler.HandleAsync(
            new ObtenerPrevisualizacionDocumentoQuery(borradorId, documentoRequeridoId),
            cancellationToken);

        return Ok(resultado);
    }

    [HttpGet("{borradorId:guid}/resumen-envio")]
    [ProducesResponseType(typeof(ResumenPrevioEnvioBorradorDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<ResumenPrevioEnvioBorradorDto>> ObtenerResumenEnvio(
        Guid borradorId,
        CancellationToken cancellationToken = default)
    {
        var resultado = await _resumenEnvioHandler.HandleAsync(
            new ObtenerResumenPrevioEnvioQuery(borradorId),
            cancellationToken);

        return Ok(resultado);
    }

    [HttpPost("{borradorId:guid}/enviar")]
    [ProducesResponseType(typeof(PostulacionDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<PostulacionDto>> EnviarPostulacion(
        Guid borradorId,
        CancellationToken cancellationToken = default)
    {
        var resultado = await _enviarPostulacionHandler.HandleAsync(
            new EnviarPostulacionCommand(borradorId),
            cancellationToken);

        return CreatedAtAction(
            nameof(PostulacionesController.ObtenerPorId),
            "Postulaciones",
            new { postulacionId = resultado.Id },
            resultado);
    }
}
