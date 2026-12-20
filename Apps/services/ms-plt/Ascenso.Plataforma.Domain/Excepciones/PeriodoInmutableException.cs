namespace Ascenso.Plataforma.Domain.Excepciones;

/// <summary>
/// Se intentó modificar un campo inmutable o un periodo académico finalizado (HTTP 409).
/// </summary>
public sealed class PeriodoInmutableException : DomainException
{
    public const string CodigoError = "PERIODO_INMUTABLE";

    public PeriodoInmutableException(string? mensaje = null)
        : base(
            CodigoError,
            409,
            string.IsNullOrWhiteSpace(mensaje)
                ? "El periodo académico o el campo indicado es inmutable en su estado actual."
                : mensaje)
    {
    }
}
