using Ascenso.Becas.Domain.Enums;

namespace Ascenso.Becas.Domain.Ports;

/// <summary>
/// Puerto de consumo de códigos OTP para operaciones sensibles.
/// </summary>
public interface IOtpClient
{
    Task<ResultadoConsumoOtp> ConsumirAsync(
        Guid autorizacionOtpId,
        Guid usuarioId,
        TipoOperacionOTP operacion,
        string recursoTipo,
        Guid recursoId,
        string huellaPayload,
        string codigo,
        CancellationToken cancellationToken = default);

    Task<ResultadoConsultaConsumoOtp> ConsultarConsumoAsync(
        Guid autorizacionOtpId,
        Guid usuarioId,
        TipoOperacionOTP operacion,
        string recursoTipo,
        Guid recursoId,
        string huellaPayload,
        CancellationToken cancellationToken = default);
}
