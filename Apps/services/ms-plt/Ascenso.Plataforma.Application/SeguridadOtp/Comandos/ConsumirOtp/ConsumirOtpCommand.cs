namespace Ascenso.Plataforma.Application.SeguridadOtp.Comandos.ConsumirOtp;

/// <summary>
/// Comando interno S2S para consumir de forma atómica e idempotente una autorización OTP (RN-PLT-03).
/// </summary>
public sealed record ConsumirOtpCommand(
    Guid AutorizacionOtpId,
    Guid UsuarioId,
    string Operacion,
    string RecursoTipo,
    Guid RecursoId,
    string HuellaPayload,
    string Codigo,
    string ClaveIdempotencia,
    string CorrelationId);
