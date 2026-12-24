namespace Ascenso.Plataforma.Domain.SeguridadOtp.Enums;

/// <summary>
/// Operaciones críticas protegidas con autorización OTP transaccional en MS-PLT (RN-PLT-03).
/// </summary>
public enum TipoOperacionOtp
{
    ConfirmarDesembolso = 1,
    RevocarBeca = 2,
    ModificarDatosPago = 3
}

/// <summary>
/// Conversión determinista entre <see cref="TipoOperacionOtp"/> y sus códigos oficiales en MAYÚSCULAS.
/// </summary>
public static class TipoOperacionOtpExtensions
{
    public const string CodigoConfirmarDesembolso = "CONFIRMAR_DESEMBOLSO";
    public const string CodigoRevocarBeca = "REVOCAR_BECA";
    public const string CodigoModificarDatosPago = "MODIFICAR_DATOS_PAGO";

    public static string ACodigo(this TipoOperacionOtp operacion) => operacion switch
    {
        TipoOperacionOtp.ConfirmarDesembolso => CodigoConfirmarDesembolso,
        TipoOperacionOtp.RevocarBeca => CodigoRevocarBeca,
        TipoOperacionOtp.ModificarDatosPago => CodigoModificarDatosPago,
        _ => throw new ArgumentOutOfRangeException(
            nameof(operacion),
            operacion,
            "Tipo de operación OTP no soportado.")
    };

    public static TipoOperacionOtp DesdeCodigo(string codigo)
    {
        if (!IntentarDesdeCodigo(codigo, out var operacion))
        {
            throw new ArgumentException(
                $"La operación OTP '{codigo}' no es válida. Valores permitidos: CONFIRMAR_DESEMBOLSO, REVOCAR_BECA, MODIFICAR_DATOS_PAGO.",
                nameof(codigo));
        }

        return operacion;
    }

    public static bool IntentarDesdeCodigo(string? codigo, out TipoOperacionOtp operacion)
    {
        if (string.IsNullOrWhiteSpace(codigo))
        {
            operacion = default;
            return false;
        }

        switch (codigo.Trim().ToUpperInvariant())
        {
            case CodigoConfirmarDesembolso:
                operacion = TipoOperacionOtp.ConfirmarDesembolso;
                return true;
            case CodigoRevocarBeca:
                operacion = TipoOperacionOtp.RevocarBeca;
                return true;
            case CodigoModificarDatosPago:
                operacion = TipoOperacionOtp.ModificarDatosPago;
                return true;
            default:
                operacion = default;
                return false;
        }
    }
}
