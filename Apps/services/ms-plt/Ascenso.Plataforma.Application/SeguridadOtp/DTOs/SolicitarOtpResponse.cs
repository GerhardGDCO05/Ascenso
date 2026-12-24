using System.Text.Json.Serialization;

namespace Ascenso.Plataforma.Application.SeguridadOtp.DTOs;

/// <summary>
/// Respuesta de emisión de una autorización OTP transaccional (<c>POST /api/v1/otp/solicitar</c>).
/// </summary>
public sealed record SolicitarOtpResponse(
    [property: JsonPropertyName("autorizacionOtpId")] Guid AutorizacionOtpId,
    [property: JsonPropertyName("fechaExpiracionUtc")] DateTimeOffset FechaExpiracionUtc);
