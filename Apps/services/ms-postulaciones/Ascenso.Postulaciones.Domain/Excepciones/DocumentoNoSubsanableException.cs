namespace Ascenso.Postulaciones.Domain.Excepciones;

/// <summary>
/// Se produce cuando un documento de postulación no se encuentra habilitado para subsanación
/// (por ejemplo, está CARGADO, APROBADO o CORREGIDO).
/// </summary>
public sealed class DocumentoNoSubsanableException : DomainException
{
    public const string CodigoError = "DOCUMENTO_NO_SUBSANABLE";

    public DocumentoNoSubsanableException(string? mensaje = null)
        : base(
            CodigoError,
            409,
            string.IsNullOrWhiteSpace(mensaje)
                ? "El documento no se encuentra habilitado para subsanación en su estado actual."
                : mensaje)
    {
    }
}
