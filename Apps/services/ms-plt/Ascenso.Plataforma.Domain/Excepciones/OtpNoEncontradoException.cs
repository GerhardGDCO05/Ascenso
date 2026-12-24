namespace Ascenso.Plataforma.Domain.Excepciones;

/// <summary>
/// Se produce cuando no existe una autorización OTP para el identificador solicitado (HTTP 404).
/// </summary>
public sealed class OtpNoEncontradoException : DomainException
{
    public const string CodigoError = "OTP_NO_ENCONTRADO";

    public OtpNoEncontradoException(string? mensaje = null)
        : base(
            CodigoError,
            404,
            string.IsNullOrWhiteSpace(mensaje)
                ? "No se encontró la autorización OTP solicitada."
                : mensaje)
    {
    }
}
