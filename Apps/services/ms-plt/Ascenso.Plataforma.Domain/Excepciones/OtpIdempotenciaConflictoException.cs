namespace Ascenso.Plataforma.Domain.Excepciones;

/// <summary>
/// Se produce cuando una clave de idempotencia ya fue utilizada para una huella de vinculación distinta (HTTP 409).
/// </summary>
public sealed class OtpIdempotenciaConflictoException : DomainException
{
    public const string CodigoError = "OTP_IDEMPOTENCIA_CONFLICTO";

    public OtpIdempotenciaConflictoException(string? mensaje = null)
        : base(
            CodigoError,
            409,
            string.IsNullOrWhiteSpace(mensaje)
                ? "La clave de idempotencia ya fue utilizada para una operación OTP diferente."
                : mensaje)
    {
    }
}
