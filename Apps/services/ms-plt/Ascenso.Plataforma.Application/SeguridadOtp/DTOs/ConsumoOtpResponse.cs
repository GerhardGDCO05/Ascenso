using System.Text.Json.Serialization;

namespace Ascenso.Plataforma.Application.SeguridadOtp.DTOs;

/// <summary>
/// Recibo verificable devuelto al consumir atómicamente una autorización OTP (<c>POST /internal/v1/otp/consumir</c>).
/// Mantiene compatibilidad total con <c>OtpClient</c> de MS-BEC (<c>consumido: true</c>).
/// </summary>
public sealed record ConsumoOtpResponse(
    [property: JsonPropertyName("consumido")] bool Consumido,
    [property: JsonPropertyName("reciboConsumoId")] Guid ReciboConsumoId,
    [property: JsonPropertyName("autorizacionOtpId")] Guid AutorizacionOtpId,
    [property: JsonPropertyName("claveIdempotencia")] string ClaveIdempotencia,
    [property: JsonPropertyName("huellaVinculacion")] string HuellaVinculacion,
    [property: JsonPropertyName("fechaConsumoUtc")] DateTimeOffset FechaConsumoUtc);
