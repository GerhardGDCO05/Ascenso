namespace Ascenso.Postulaciones.Domain.Excepciones;

/// <summary>
/// Se produce cuando un archivo adjuntado al borrador incumple formato, tamaño o integridad.
/// </summary>
public sealed class DocumentoSoporteInvalidoException : DomainException
{
    public const string CodigoError = "DOCUMENTO_SOPORTE_INVALIDO";

    public DocumentoSoporteInvalidoException(string mensaje)
        : base(
            CodigoError,
            422,
            string.IsNullOrWhiteSpace(mensaje)
                ? "El documento de soporte cargado no cumple los requisitos permitidos."
                : mensaje)
    {
    }
}
