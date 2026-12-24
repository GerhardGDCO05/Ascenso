namespace Ascenso.Plataforma.Domain.Excepciones;

/// <summary>
/// Se produce cuando se intenta consumir una autorización OTP cuya vigencia de 5 minutos ya venció (HTTP 410).
/// </summary>
public sealed class OtpExpiradoException : DomainException
{
    public const string CodigoError = "OTP_EXPIRADO";

    public OtpExpiradoException(string? mensaje = null)
        : base(
            CodigoError,
            410,
            string.IsNullOrWhiteSpace(mensaje)
                ? "La autorización OTP ha expirado y ya no puede consumirse."
                : mensaje)
    {
    }
}
