using System.Text.Json.Serialization;

namespace Ascenso.Plataforma.Application.SeguridadOtp.DTOs;

/// <summary>
/// Estado de conciliación de una autorización o consumo OTP (<c>GET /internal/v1/otp/consumos/{claveIdempotencia}</c>).
/// Nunca incluye el código OTP ni su hash.
/// </summary>
public sealed record EstadoConsumoOtpResponse(
    [property: JsonPropertyName("estado")] string Estado,
    [property: JsonPropertyName("reciboConsumoId")] Guid? ReciboConsumoId,
    [property: JsonPropertyName("autorizacionOtpId")] Guid AutorizacionOtpId,
    [property: JsonPropertyName("claveIdempotencia")] string ClaveIdempotencia,
    [property: JsonPropertyName("huellaVinculacion")] string HuellaVinculacion,
    [property: JsonPropertyName("fechaConsumoUtc")] DateTimeOffset? FechaConsumoUtc);
