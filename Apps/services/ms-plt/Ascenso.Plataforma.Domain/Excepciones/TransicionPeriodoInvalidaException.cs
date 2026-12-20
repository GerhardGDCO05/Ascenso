namespace Ascenso.Plataforma.Domain.Excepciones;

/// <summary>
/// Se intentó ejecutar una transición de estado no permitida sobre un periodo académico (HTTP 409).
/// </summary>
public sealed class TransicionPeriodoInvalidaException : DomainException
{
    public const string CodigoError = "TRANSICION_INVALIDA";

    public TransicionPeriodoInvalidaException(string? mensaje = null)
        : base(
            CodigoError,
            409,
            string.IsNullOrWhiteSpace(mensaje)
                ? "La transición de estado solicitada para el periodo académico no es válida."
                : mensaje)
    {
    }
}
