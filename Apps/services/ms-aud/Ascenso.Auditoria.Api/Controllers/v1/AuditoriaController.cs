using Ascenso.Auditoria.Api.Seguridad;
using Ascenso.Auditoria.Application.Auditoria.Consultas.ObtenerRegistrosAuditoria;
using Ascenso.Auditoria.Application.Auditoria.Consultas.VerificarIntegridadCadena;
using Ascenso.Auditoria.Application.Comun;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Auditoria.Api.Controllers.v1;

/// <summary>
/// Consulta de la bitácora de decisiones (HU-35B). Solo lectura: no existe ninguna
/// ruta para modificar ni eliminar registros (HU-35A).
/// </summary>
[ApiController]
[Route("api/v1/auditoria")]
[Authorize(Policy = PermisosAuditoria.Leer)]
public sealed class AuditoriaController : ControllerBase
{
    private readonly ObtenerRegistrosAuditoriaQueryHandler _obtenerRegistros;
    private readonly VerificarIntegridadCadenaQueryHandler _verificarIntegridad;

    public AuditoriaController(
        ObtenerRegistrosAuditoriaQueryHandler obtenerRegistros,
        VerificarIntegridadCadenaQueryHandler verificarIntegridad)
    {
        _obtenerRegistros = obtenerRegistros ?? throw new ArgumentNullException(nameof(obtenerRegistros));
        _verificarIntegridad = verificarIntegridad ?? throw new ArgumentNullException(nameof(verificarIntegridad));
    }

    /// <summary>
    /// Busca en la bitácora por rango de fechas, postulante o becario, beca, programa
    /// o usuario resolutor, en orden cronológico y paginada.
    /// </summary>
    [HttpGet("registros")]
    [ProducesResponseType(typeof(PaginaResultado<RegistroAuditoriaDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PaginaResultado<RegistroAuditoriaDto>>> BuscarRegistros(
        [FromQuery] DateTimeOffset? desde,
        [FromQuery] DateTimeOffset? hasta,
        [FromQuery] Guid? postulanteId,
        [FromQuery] Guid? becaId,
        [FromQuery] Guid? programaId,
        [FromQuery] Guid? usuarioAutorId,
        [FromQuery] int pagina = 1,
        [FromQuery] int tamanoPagina = 20,
        CancellationToken cancellationToken = default)
    {
        var resultado = await _obtenerRegistros.HandleAsync(
            new ObtenerRegistrosAuditoriaQuery(desde, hasta, postulanteId, becaId, programaId, usuarioAutorId, pagina, tamanoPagina),
            cancellationToken);

        return Ok(resultado);
    }

    /// <summary>
    /// Recalcula la cadena SHA-256 e informa si está íntegra o la primera secuencia alterada.
    /// </summary>
    [HttpGet("integridad")]
    [ProducesResponseType(typeof(ResultadoIntegridadCadenaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<ResultadoIntegridadCadenaDto>> VerificarIntegridad(
        CancellationToken cancellationToken = default)
        => Ok(await _verificarIntegridad.HandleAsync(new VerificarIntegridadCadenaQuery(), cancellationToken));
}
