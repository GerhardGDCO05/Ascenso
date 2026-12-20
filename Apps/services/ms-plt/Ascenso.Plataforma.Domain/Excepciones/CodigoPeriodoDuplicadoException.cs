namespace Ascenso.Plataforma.Domain.Excepciones;

/// <summary>
/// Ya existe un periodo académico con el mismo código normalizado (HTTP 409).
/// </summary>
public sealed class CodigoPeriodoDuplicadoException : DomainException
{
    public const string CodigoError = "CODIGO_PERIODO_DUPLICADO";

    public CodigoPeriodoDuplicadoException(string? mensaje = null)
        : base(
            CodigoError,
            409,
            string.IsNullOrWhiteSpace(mensaje)
                ? "Ya existe un periodo académico con el mismo código."
                : mensaje)
    {
    }
}
