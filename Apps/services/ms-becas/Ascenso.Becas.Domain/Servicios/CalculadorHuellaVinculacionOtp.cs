using System.Security.Cryptography;
using System.Text;
using Ascenso.Becas.Domain.Enums;

namespace Ascenso.Becas.Domain.Servicios;

public static class CalculadorHuellaVinculacionOtp
{
    public static string Calcular(
        Guid autorizacionOtpId,
        Guid usuarioId,
        TipoOperacionOTP operacion,
        string recursoTipo,
        Guid recursoId,
        string huellaPayload)
    {
        if (autorizacionOtpId == Guid.Empty)
            throw new ArgumentException("La autorización OTP es obligatoria.", nameof(autorizacionOtpId));
        if (usuarioId == Guid.Empty)
            throw new ArgumentException("El usuario es obligatorio.", nameof(usuarioId));
        if (recursoId == Guid.Empty)
            throw new ArgumentException("El recurso es obligatorio.", nameof(recursoId));
        ArgumentException.ThrowIfNullOrWhiteSpace(recursoTipo);
        ArgumentException.ThrowIfNullOrWhiteSpace(huellaPayload);

        var textoCanonico = string.Join("|",
            autorizacionOtpId.ToString("D"),
            usuarioId.ToString("D"),
            operacion.ACodigo(),
            recursoTipo.Trim().ToUpperInvariant(),
            recursoId.ToString("D"),
            huellaPayload.Trim().ToUpperInvariant());
        return Convert.ToHexStringLower(
            SHA256.HashData(Encoding.UTF8.GetBytes(textoCanonico)));
    }
}
