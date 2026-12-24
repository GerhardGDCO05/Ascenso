namespace Ascenso.Plataforma.Application.SeguridadOtp.Consultas.ObtenerConsumoOtp;

/// <summary>
/// Consulta interna de solo lectura para conciliar el estado de una autorización o consumo OTP
/// a partir de su clave de idempotencia sin exponer el código ni su hash.
/// </summary>
public sealed record ObtenerConsumoOtpQuery(string ClaveIdempotencia);
