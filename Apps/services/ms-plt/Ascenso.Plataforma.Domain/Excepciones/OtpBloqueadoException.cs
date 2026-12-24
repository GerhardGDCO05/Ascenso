namespace Ascenso.Plataforma.Domain.Excepciones;

/// <summary>
/// Se produce cuando el usuario o la autorización OTP se encuentran bloqueados temporalmente por intentos fallidos (HTTP 403).
/// </summary>
public sealed class OtpBloqueadoException : DomainException
{
    public const string CodigoError = "OTP_BLOQUEADO";

    public OtpBloqueadoException(string? mensaje = null)
        : base(
            CodigoError,
            403,
            string.IsNullOrWhiteSpace(mensaje)
                ? "La autorización OTP se encuentra bloqueada temporalmente por superar el límite de intentos fallidos."
                : mensaje)
    {
    }
}
