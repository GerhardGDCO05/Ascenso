namespace Ascenso.Postulaciones.Domain.Excepciones;

/// <summary>
/// Se produce cuando el coordinador rechaza un documento sin indicar un motivo válido
/// o con una fecha límite de corrección inválida.
/// </summary>
public sealed class MotivoRechazoInvalidoException : DomainException
{
    public const string CodigoError = "MOTIVO_RECHAZO_INVALIDO";

    public MotivoRechazoInvalidoException(string? mensaje = null)
        : base(
            CodigoError,
            422,
            string.IsNullOrWhiteSpace(mensaje)
                ? "El motivo de rechazo documental es obligatorio."
                : mensaje)
    {
    }
}
