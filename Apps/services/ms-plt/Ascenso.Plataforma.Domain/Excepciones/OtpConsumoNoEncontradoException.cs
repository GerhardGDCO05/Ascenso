namespace Ascenso.Plataforma.Domain.Excepciones;

/// <summary>
/// Se produce cuando no existe un consumo ni una autorización OTP conciliable para la clave de idempotencia consultada (HTTP 404).
/// </summary>
public sealed class OtpConsumoNoEncontradoException : DomainException
{
    public const string CodigoError = "OTP_CONSUMO_NO_ENCONTRADO";

    public OtpConsumoNoEncontradoException(string? mensaje = null)
        : base(
            CodigoError,
            404,
            string.IsNullOrWhiteSpace(mensaje)
                ? "No se encontró registro de consumo OTP para la clave de idempotencia indicada."
                : mensaje)
    {
    }
}
