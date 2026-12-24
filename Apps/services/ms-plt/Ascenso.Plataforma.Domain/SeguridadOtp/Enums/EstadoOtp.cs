namespace Ascenso.Plataforma.Domain.SeguridadOtp.Enums;

/// <summary>
/// Estado del ciclo de vida de una autorización OTP transaccional (RN-PLT-03).
/// </summary>
public enum EstadoOtp
{
    Pendiente = 1,
    Consumida = 2,
    Expirada = 3,
    Bloqueada = 4
}

/// <summary>
/// Conversión determinista entre <see cref="EstadoOtp"/> y sus códigos oficiales en MAYÚSCULAS.
/// </summary>
public static class EstadoOtpExtensions
{
    public const string CodigoPendiente = "PENDIENTE";
    public const string CodigoConsumida = "CONSUMIDA";
    public const string CodigoExpirada = "EXPIRADA";
    public const string CodigoBloqueada = "BLOQUEADA";

    public static string ACodigo(this EstadoOtp estado) => estado switch
    {
        EstadoOtp.Pendiente => CodigoPendiente,
        EstadoOtp.Consumida => CodigoConsumida,
        EstadoOtp.Expirada => CodigoExpirada,
        EstadoOtp.Bloqueada => CodigoBloqueada,
        _ => throw new ArgumentOutOfRangeException(
            nameof(estado),
            estado,
            "Estado de autorización OTP no soportado.")
    };

    public static EstadoOtp DesdeCodigo(string codigo)
    {
        if (!IntentarDesdeCodigo(codigo, out var estado))
        {
            throw new ArgumentException(
                $"El estado OTP '{codigo}' no es válido. Valores permitidos: PENDIENTE, CONSUMIDA, EXPIRADA, BLOQUEADA.",
                nameof(codigo));
        }

        return estado;
    }

    public static bool IntentarDesdeCodigo(string? codigo, out EstadoOtp estado)
    {
        if (string.IsNullOrWhiteSpace(codigo))
        {
            estado = default;
            return false;
        }

        switch (codigo.Trim().ToUpperInvariant())
        {
            case CodigoPendiente:
                estado = EstadoOtp.Pendiente;
                return true;
            case CodigoConsumida:
                estado = EstadoOtp.Consumida;
                return true;
            case CodigoExpirada:
                estado = EstadoOtp.Expirada;
                return true;
            case CodigoBloqueada:
                estado = EstadoOtp.Bloqueada;
                return true;
            default:
                estado = default;
                return false;
        }
    }
}
