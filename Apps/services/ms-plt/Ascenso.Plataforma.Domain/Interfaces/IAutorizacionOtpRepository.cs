using Ascenso.Plataforma.Domain.SeguridadOtp.Agregados;

namespace Ascenso.Plataforma.Domain.Interfaces;

/// <summary>
/// Puerto de persistencia para autorizaciones OTP transaccionales (RN-PLT-03).
/// </summary>
public interface IAutorizacionOtpRepository
{
    Task<AutorizacionOTP?> ObtenerPorIdConBloqueoAsync(
        Guid autorizacionOtpId,
        CancellationToken ct = default);

    Task<AutorizacionOTP?> ObtenerPorClaveIdempotenciaAsync(
        string claveIdempotencia,
        CancellationToken ct = default);

    Task<AutorizacionOTP?> ObtenerPorIdSoloLecturaAsync(
        Guid autorizacionOtpId,
        CancellationToken ct = default);

    Task<bool> ExisteBloqueoVigenteUsuarioAsync(
        Guid usuarioId,
        DateTimeOffset ahoraUtc,
        CancellationToken ct = default);

    Task AgregarAsync(
        AutorizacionOTP autorizacion,
        CancellationToken ct = default);
}
