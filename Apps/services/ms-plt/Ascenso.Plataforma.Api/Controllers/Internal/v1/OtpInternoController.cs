using Ascenso.Plataforma.Api.Seguridad;
using Ascenso.Plataforma.Application.SeguridadOtp.Comandos.ConsumirOtp;
using Ascenso.Plataforma.Application.SeguridadOtp.Consultas.ObtenerConsumoOtp;
using Ascenso.Plataforma.Application.SeguridadOtp.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Plataforma.Api.Controllers.Internal.v1;

/// <summary>
/// Contratos internos S2S de consumo atómico e idempotente y conciliación de autorizaciones OTP (RN-PLT-03).
/// Jamás devuelve <c>401 Unauthorized</c> por errores de validación OTP; <c>401</c> se reserva exclusivamente
/// para fallos de autenticación S2S.
/// </summary>
[ApiController]
[Route("internal/v1/otp")]
[Authorize(Policy = PoliticasPermisosPlataforma.ServicioInterno)]
public sealed class OtpInternoController : ControllerBase
{
    public const string EncabezadoIdempotencia = "Idempotency-Key";
    public const string EncabezadoCorrelacion = "X-Correlation-Id";

    private readonly ConsumirOtpCommandHandler _consumirHandler;
    private readonly ObtenerConsumoOtpQueryHandler _obtenerConsumoHandler;

    public OtpInternoController(
        ConsumirOtpCommandHandler consumirHandler,
        ObtenerConsumoOtpQueryHandler obtenerConsumoHandler)
    {
        ArgumentNullException.ThrowIfNull(consumirHandler);
        ArgumentNullException.ThrowIfNull(obtenerConsumoHandler);

        _consumirHandler = consumirHandler;
        _obtenerConsumoHandler = obtenerConsumoHandler;
    }

    /// <summary>
    /// Consume de forma atómica e idempotente una autorización OTP bajo bloqueo pesimista
    /// y devuelve un recibo verificable compatible con <c>OtpClient</c> de MS-BEC.
    /// </summary>
    [HttpPost("consumir")]
    [ProducesResponseType<ConsumoOtpResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status410Gone)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<ConsumoOtpResponse>> Consumir(
        [FromHeader(Name = EncabezadoIdempotencia)] string? claveIdempotencia,
        [FromHeader(Name = EncabezadoCorrelacion)] string? correlationId,
        [FromBody] ConsumirOtpRequest request,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var respuesta = await _consumirHandler.EjecutarAsync(
            new ConsumirOtpCommand(
                request.AutorizacionOtpId,
                request.UsuarioId,
                request.Operacion,
                request.RecursoTipo,
                request.RecursoId,
                request.HuellaPayload,
                request.Codigo,
                claveIdempotencia ?? string.Empty,
                correlationId ?? string.Empty),
            ct);

        return Ok(respuesta);
    }

    /// <summary>
    /// Consulta de solo lectura para conciliar el estado de una autorización o consumo OTP
    /// sin recibir ni devolver el código OTP ni su hash.
    /// </summary>
    [HttpGet("consumos/{claveIdempotencia}")]
    [ProducesResponseType<EstadoConsumoOtpResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<EstadoConsumoOtpResponse>> ObtenerConsumo(
        [FromRoute] string claveIdempotencia,
        CancellationToken ct = default)
    {
        var respuesta = await _obtenerConsumoHandler.EjecutarAsync(
            new ObtenerConsumoOtpQuery(claveIdempotencia),
            ct);

        return Ok(respuesta);
    }
}

public sealed record ConsumirOtpRequest(
    Guid AutorizacionOtpId,
    Guid UsuarioId,
    string Operacion,
    string RecursoTipo,
    Guid RecursoId,
    string HuellaPayload,
    string Codigo);
