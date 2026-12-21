using Ascenso.Auditoria.Api.Seguridad;
using Ascenso.Auditoria.Application.Consentimientos.Comandos.OtorgarConsentimiento;
using Ascenso.Auditoria.Application.Consentimientos.Comandos.RevocarConsentimiento;
using Ascenso.Auditoria.Application.Consentimientos.Consultas;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Auditoria.Api.Controllers.v1;

/// <summary>
/// Consentimientos del becario para aparecer de forma individual en los reportes de
/// impacto a donantes (HU-33A). El becario solo gestiona los suyos: el postulante se toma
/// del claim <c>postulante_id</c>, nunca del cuerpo ni de la URL.
/// </summary>
[ApiController]
[Route("api/v1/consentimientos")]
[Authorize(Policy = PermisosReportes.GestionarConsentimientoPropio)]
public sealed class ConsentimientosController : ControllerBase
{
    private readonly OtorgarConsentimientoCommandHandler _otorgar;
    private readonly RevocarConsentimientoCommandHandler _revocar;
    private readonly ObtenerMisConsentimientosQueryHandler _listar;

    public ConsentimientosController(
        OtorgarConsentimientoCommandHandler otorgar,
        RevocarConsentimientoCommandHandler revocar,
        ObtenerMisConsentimientosQueryHandler listar)
    {
        _otorgar = otorgar ?? throw new ArgumentNullException(nameof(otorgar));
        _revocar = revocar ?? throw new ArgumentNullException(nameof(revocar));
        _listar = listar ?? throw new ArgumentNullException(nameof(listar));
    }

    /// <summary>
    /// Otorga el consentimiento para una beca propia y un donante.
    /// </summary>
    [HttpPost]
    [ProducesResponseType(typeof(ConsentimientoCreadoResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ConsentimientoCreadoResponse>> Otorgar(
        [FromBody] OtorgarConsentimientoRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!TryObtenerIdentidad(out var postulanteId, out var usuarioId))
        {
            return Forbid();
        }

        var id = await _otorgar.HandleAsync(
            new OtorgarConsentimientoCommand(postulanteId, usuarioId, request.BecaId, request.DonanteId, request.AlcanceConsentimiento),
            cancellationToken);

        return CreatedAtAction(nameof(ListarMios), null, new ConsentimientoCreadoResponse(id));
    }

    /// <summary>
    /// Consentimientos del becario en sesión, vigentes y revocados.
    /// </summary>
    [HttpGet("mios")]
    [ProducesResponseType(typeof(IReadOnlyList<ConsentimientoDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<ConsentimientoDto>>> ListarMios(CancellationToken cancellationToken = default)
    {
        if (!TryObtenerIdentidad(out var postulanteId, out _))
        {
            return Forbid();
        }

        return Ok(await _listar.HandleAsync(new ObtenerMisConsentimientosQuery(postulanteId), cancellationToken));
    }

    /// <summary>
    /// Revoca un consentimiento propio.
    /// </summary>
    [HttpPost("{consentimientoId:guid}/revocacion")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Revocar(Guid consentimientoId, CancellationToken cancellationToken = default)
    {
        if (!TryObtenerIdentidad(out var postulanteId, out var usuarioId))
        {
            return Forbid();
        }

        await _revocar.HandleAsync(new RevocarConsentimientoCommand(consentimientoId, postulanteId, usuarioId), cancellationToken);
        return NoContent();
    }

    private bool TryObtenerIdentidad(out Guid postulanteId, out Guid usuarioId)
    {
        usuarioId = Guid.Empty;
        return Guid.TryParse(User.FindFirst(PoliticasHistorial.ClaimPostulante)?.Value, out postulanteId)
            && Guid.TryParse(User.FindFirst(PoliticasHistorial.ClaimUsuario)?.Value, out usuarioId);
    }
}

/// <summary>
/// Cuerpo para otorgar un consentimiento.
/// </summary>
public sealed record OtorgarConsentimientoRequest(Guid BecaId, Guid DonanteId, string? AlcanceConsentimiento);

/// <summary>
/// Identificador del consentimiento creado.
/// </summary>
public sealed record ConsentimientoCreadoResponse(Guid Id);
