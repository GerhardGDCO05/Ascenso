namespace Ascenso.Plataforma.Domain.Excepciones;

/// <summary>
/// Se produce cuando los datos de una consulta o mensaje no cumplen las invariantes de validación (HTTP 400).
/// </summary>
public sealed class MensajeConsultaInvalidoException : DomainException
{
    public const string CodigoError = "MENSAJE_CONSULTA_INVALIDO";

    public MensajeConsultaInvalidoException(string mensaje)
        : base(
            CodigoError,
            400,
            string.IsNullOrWhiteSpace(mensaje)
                ? "Los datos de la consulta o mensaje no son válidos."
                : mensaje)
    {
    }
}
