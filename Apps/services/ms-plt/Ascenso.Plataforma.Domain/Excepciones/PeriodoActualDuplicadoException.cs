namespace Ascenso.Plataforma.Domain.Excepciones;

/// <summary>
/// Violación de la invariante RN-PLT-04: solo un periodo académico puede ser actual a la vez (HTTP 409).
/// </summary>
public sealed class PeriodoActualDuplicadoException : DomainException
{
    public const string CodigoError = "PERIODO_ACTUAL_DUPLICADO";

    public PeriodoActualDuplicadoException(string? mensaje = null)
        : base(
            CodigoError,
            409,
            string.IsNullOrWhiteSpace(mensaje)
                ? "Ya existe un periodo académico marcado como actual."
                : mensaje)
    {
    }
}
