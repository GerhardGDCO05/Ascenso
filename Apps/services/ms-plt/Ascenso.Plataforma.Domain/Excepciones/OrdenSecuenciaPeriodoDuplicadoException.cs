namespace Ascenso.Plataforma.Domain.Excepciones;

/// <summary>
/// Ya existe un periodo académico con el mismo orden de secuencia (HTTP 409).
/// </summary>
public sealed class OrdenSecuenciaPeriodoDuplicadoException : DomainException
{
    public const string CodigoError = "ORDEN_SECUENCIA_PERIODO_DUPLICADO";

    public OrdenSecuenciaPeriodoDuplicadoException(string? mensaje = null)
        : base(
            CodigoError,
            409,
            string.IsNullOrWhiteSpace(mensaje)
                ? "Ya existe un periodo académico con el mismo orden de secuencia."
                : mensaje)
    {
    }
}
