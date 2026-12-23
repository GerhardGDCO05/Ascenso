namespace Ascenso.Postulaciones.Domain.Excepciones;

/// <summary>
/// Se produce cuando se intenta otorgar una postulación que ya se encuentra en estado
/// <c>OTORGADA</c> utilizando una <c>Idempotency-Key</c> distinta a la registrada.
/// </summary>
public sealed class PostulacionYaOtorgadaException : DomainException
{
    public const string CodigoError = "POSTULACION_YA_OTORGADA";

    public PostulacionYaOtorgadaException(string? mensaje = null)
        : base(
            CodigoError,
            409,
            string.IsNullOrWhiteSpace(mensaje)
                ? "La postulación ya fue otorgada previamente con una clave de idempotencia diferente."
                : mensaje)
    {
    }
}
