using Ascenso.Auditoria.Api.Seguridad;
using Ascenso.Auditoria.Application.AuditoriaExterna.Comandos;
using Ascenso.Auditoria.Application.AuditoriaExterna.Consultas;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Auditoria.Api.Controllers.v1;

/// <summary>
/// Paquete descargable para entes reguladores o auditores externos (RF-36, HU-36B).
/// Exige <c>auditoria:exportar_externa</c> y segundo factor.
/// </summary>
[ApiController]
[Route("api/v1/auditoria-externa")]
[Authorize(Policy = PermisosAuditoriaExterna.Exportar)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public sealed class PaquetesAuditoriaController : ControllerBase
{
    public const string CabeceraCodigo = "X-Codigo-Verificacion";
    public const string CabeceraHash = "X-Hash-Sha256";
    public const string CabeceraNeto = "X-Neto-Desembolsado";

    private readonly GenerarPaqueteAuditoriaCommandHandler _generar;
    private readonly ObtenerPaqueteAuditoriaQueryHandler _obtener;

    public PaquetesAuditoriaController(GenerarPaqueteAuditoriaCommandHandler generar, ObtenerPaqueteAuditoriaQueryHandler obtener)
    {
        _generar = generar ?? throw new ArgumentNullException(nameof(generar));
        _obtener = obtener ?? throw new ArgumentNullException(nameof(obtener));
    }

    /// <summary>
    /// Genera y descarga el ZIP de la plantilla: resumen (PDF o Excel) con sello, CSV de
    /// desembolsos, nómina y respaldos según la plantilla, y manifiesto con huellas.
    /// </summary>
    [HttpPost("plantillas/{plantillaId:guid}/paquetes")]
    [Produces("application/zip", "application/problem+json")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Generar(Guid plantillaId, CancellationToken cancellationToken = default)
    {
        if (!Guid.TryParse(User.FindFirst(PoliticasHistorial.ClaimUsuario)?.Value, out var usuarioId))
        {
            return Forbid();
        }

        var paquete = await _generar.HandleAsync(
            new GenerarPaqueteAuditoriaCommand(plantillaId, usuarioId, Requiere2FAHandler.TieneSegundoFactor(User)),
            cancellationToken);

        Response.Headers[CabeceraCodigo] = paquete.CodigoVerificacion.ToString();
        Response.Headers[CabeceraHash] = paquete.HashSha256;
        Response.Headers[CabeceraNeto] = paquete.NetoDesembolsadoPorMoneda;
        return File(paquete.Contenido, "application/zip", paquete.NombreArchivo);
    }

    /// <summary>Constancia de un paquete por su código de verificación.</summary>
    [HttpGet("paquetes/{codigoVerificacion:guid}")]
    [ProducesResponseType(typeof(PaqueteAuditoriaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PaqueteAuditoriaDto>> Obtener(Guid codigoVerificacion, CancellationToken cancellationToken = default)
        => Ok(await _obtener.HandleAsync(new ObtenerPaqueteAuditoriaQuery(codigoVerificacion), cancellationToken));
}
