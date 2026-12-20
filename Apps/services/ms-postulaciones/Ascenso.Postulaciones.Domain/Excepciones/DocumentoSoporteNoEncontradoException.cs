namespace Ascenso.Postulaciones.Domain.Excepciones;

/// <summary>
/// Se produce cuando el documento requerido o cargado en el borrador no existe.
/// </summary>
public sealed class DocumentoSoporteNoEncontradoException : DomainException
{
    public const string CodigoError = "DOCUMENTO_SOPORTE_NO_ENCONTRADO";

    public DocumentoSoporteNoEncontradoException(string? mensaje = null)
        : base(
            CodigoError,
            404,
            string.IsNullOrWhiteSpace(mensaje)
                ? "El documento solicitado no existe en el borrador de postulación."
                : mensaje)
    {
    }
}
