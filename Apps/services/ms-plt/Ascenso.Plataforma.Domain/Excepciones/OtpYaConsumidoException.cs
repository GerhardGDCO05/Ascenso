namespace Ascenso.Plataforma.Domain.Excepciones;

/// <summary>
/// Se produce cuando una autorización OTP ya fue consumida previamente con otra clave de idempotencia (HTTP 409).
/// </summary>
public sealed class OtpYaConsumidoException : DomainException
{
    public const string CodigoError = "OTP_YA_CONSUMIDO";

    public OtpYaConsumidoException(string? mensaje = null)
        : base(
            CodigoError,
            409,
            string.IsNullOrWhiteSpace(mensaje)
                ? "La autorización OTP ya fue consumida anteriormente."
                : mensaje)
    {
    }
}
