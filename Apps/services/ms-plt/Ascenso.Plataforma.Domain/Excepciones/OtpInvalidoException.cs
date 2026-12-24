namespace Ascenso.Plataforma.Domain.Excepciones;

/// <summary>
/// Se produce cuando el código OTP o la tupla de vinculación no coinciden con la autorización emitida (HTTP 422).
/// Nunca devuelve 401 para no invalidar el token de servicio interno.
/// </summary>
public sealed class OtpInvalidoException : DomainException
{
    public const string CodigoError = "OTP_INVALIDO";

    public OtpInvalidoException(string? mensaje = null)
        : base(
            CodigoError,
            422,
            string.IsNullOrWhiteSpace(mensaje)
                ? "El código OTP o los datos de vinculación de la operación no son válidos."
                : mensaje)
    {
    }
}
