namespace Ascenso.Plataforma.Domain.Excepciones;

/// <summary>
/// Se produce cuando el usuario autenticado no tiene un correo electrónico resoluble ni activo para entregar el código OTP (HTTP 422).
/// </summary>
public sealed class OtpCorreoNoDisponibleException : DomainException
{
    public const string CodigoError = "OTP_CORREO_NO_DISPONIBLE";

    public OtpCorreoNoDisponibleException(string? mensaje = null)
        : base(
            CodigoError,
            422,
            string.IsNullOrWhiteSpace(mensaje)
                ? "No existe un correo electrónico activo disponible para enviar el código OTP."
                : mensaje)
    {
    }
}
