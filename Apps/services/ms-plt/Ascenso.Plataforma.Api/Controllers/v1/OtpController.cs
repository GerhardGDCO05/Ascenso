using Ascenso.Plataforma.Application.SeguridadOtp.Comandos.SolicitarOtp;
using Ascenso.Plataforma.Application.SeguridadOtp.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Plataforma.Api.Controllers.v1;

/// <summary>
/// Endpoints públicos autenticados para emisión de códigos OTP transaccionales (RN-PLT-03).
/// </summary>
[ApiController]
[Route("api/v1/otp")]
[Authorize]
public sealed class OtpController : ControllerBase
{
    private readonly SolicitarOtpCommandHandler _solicitarHandler;

    public OtpController(SolicitarOtpCommandHandler solicitarHandler)
    {
        ArgumentNullException.ThrowIfNull(solicitarHandler);
        _solicitarHandler = solicitarHandler;
    }

    /// <summary>
    /// Emite una autorización OTP vinculada a una operación crítica para el usuario autenticado
    /// (el identificador se extrae únicamente del claim <c>sub</c> del JWT).
    /// </summary>
    [HttpPost("solicitar")]
    [ProducesResponseType<SolicitarOtpResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<SolicitarOtpResponse>> Solicitar(
        [FromBody] SolicitarOtpRequest request,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var ipSolicitud = ResolverIpSolicitud();
        var respuesta = await _solicitarHandler.EjecutarAsync(
            new SolicitarOtpCommand(
                request.Operacion,
                request.RecursoTipo,
                request.RecursoId,
                request.HuellaPayload,
                ipSolicitud),
            ct);

        return StatusCode(StatusCodes.Status201Created, respuesta);
    }

    private string? ResolverIpSolicitud()
    {
        var forwardedFor = Request.Headers["X-Forwarded-For"].FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(forwardedFor))
        {
            var primeraIp = forwardedFor.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(primeraIp))
            {
                return primeraIp;
            }
        }

        return HttpContext.Connection.RemoteIpAddress?.ToString();
    }
}

public sealed record SolicitarOtpRequest(
    string Operacion,
    string RecursoTipo,
    Guid RecursoId,
    string HuellaPayload);
