using System.Security.Cryptography;
using System.Text;
using Ascenso.Plataforma.Domain.SeguridadOtp.Enums;

namespace Ascenso.Plataforma.Domain.SeguridadOtp.Servicios;

/// <summary>
/// Servicio de dominio puro y sin estado que calcula la huella canónica SHA-256
/// de vinculación entre una autorización OTP y la operación crítica objetivo (RN-PLT-03).
/// </summary>
public static class CalculadorHuellaVinculacionOtp
{
    public static string NormalizarRecursoTipo(string recursoTipo)
    {
        if (string.IsNullOrWhiteSpace(recursoTipo))
        {
            throw new ArgumentException("El tipo de recurso es obligatorio.", nameof(recursoTipo));
        }

        return recursoTipo.Trim().ToUpperInvariant();
    }

    public static string NormalizarHuellaPayload(string huellaPayload)
    {
        if (string.IsNullOrWhiteSpace(huellaPayload))
        {
            throw new ArgumentException("La huella del payload es obligatoria.", nameof(huellaPayload));
        }

        return huellaPayload.Trim().ToUpperInvariant();
    }

    public static string Calcular(
        Guid autorizacionOtpId,
        Guid usuarioId,
        TipoOperacionOtp operacion,
        string recursoTipo,
        Guid recursoId,
        string huellaPayload)
    {
        if (autorizacionOtpId == Guid.Empty)
        {
            throw new ArgumentException("El identificador de la autorización OTP es obligatorio.", nameof(autorizacionOtpId));
        }

        if (usuarioId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del usuario es obligatorio.", nameof(usuarioId));
        }

        if (recursoId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del recurso es obligatorio.", nameof(recursoId));
        }

        var operacionCodigo = operacion.ACodigo();
        var recursoTipoNormalizado = NormalizarRecursoTipo(recursoTipo);
        var huellaPayloadNormalizada = NormalizarHuellaPayload(huellaPayload);

        var textoCanonico =
            $"{autorizacionOtpId:D}|{usuarioId:D}|{operacionCodigo}|{recursoTipoNormalizado}|{recursoId:D}|{huellaPayloadNormalizada}";

        var bytes = Encoding.UTF8.GetBytes(textoCanonico);
        var hash = SHA256.HashData(bytes);

        return Convert.ToHexStringLower(hash);
    }
}
