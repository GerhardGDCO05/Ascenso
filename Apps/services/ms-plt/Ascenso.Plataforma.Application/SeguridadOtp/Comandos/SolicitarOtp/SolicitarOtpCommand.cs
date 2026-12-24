namespace Ascenso.Plataforma.Application.SeguridadOtp.Comandos.SolicitarOtp;

/// <summary>
/// Comando para emitir una autorización OTP vinculada a una operación crítica para el usuario autenticado.
/// </summary>
public sealed record SolicitarOtpCommand(
    string Operacion,
    string RecursoTipo,
    Guid RecursoId,
    string HuellaPayload,
    string? IpSolicitud = null);
