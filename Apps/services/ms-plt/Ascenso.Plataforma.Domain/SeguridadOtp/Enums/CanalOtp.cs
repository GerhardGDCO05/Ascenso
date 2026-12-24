namespace Ascenso.Plataforma.Domain.SeguridadOtp.Enums;

/// <summary>
/// Canal de entrega utilizado para enviar el código OTP al usuario autenticado (RN-PLT-03).
/// </summary>
public enum CanalOtp
{
    CorreoElectronico = 1
}

/// <summary>
/// Conversión determinista entre <see cref="CanalOtp"/> y sus códigos oficiales en MAYÚSCULAS.
/// </summary>
public static class CanalOtpExtensions
{
    public const string CodigoCorreoElectronico = "CORREO_ELECTRONICO";

    public static string ACodigo(this CanalOtp canal) => canal switch
    {
        CanalOtp.CorreoElectronico => CodigoCorreoElectronico,
        _ => throw new ArgumentOutOfRangeException(
            nameof(canal),
            canal,
            "Canal OTP no soportado.")
    };

    public static CanalOtp DesdeCodigo(string codigo)
    {
        if (!IntentarDesdeCodigo(codigo, out var canal))
        {
            throw new ArgumentException(
                $"El canal OTP '{codigo}' no es válido. Valores permitidos: CORREO_ELECTRONICO.",
                nameof(codigo));
        }

        return canal;
    }

    public static bool IntentarDesdeCodigo(string? codigo, out CanalOtp canal)
    {
        if (string.IsNullOrWhiteSpace(codigo))
        {
            canal = default;
            return false;
        }

        switch (codigo.Trim().ToUpperInvariant())
        {
            case CodigoCorreoElectronico:
                canal = CanalOtp.CorreoElectronico;
                return true;
            default:
                canal = default;
                return false;
        }
    }
}
