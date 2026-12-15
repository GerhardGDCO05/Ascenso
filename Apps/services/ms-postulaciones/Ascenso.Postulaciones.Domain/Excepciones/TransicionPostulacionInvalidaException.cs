namespace Ascenso.Postulaciones.Domain.Excepciones;

/// <summary>
/// Se produce cuando se solicita una transición de estado no permitida sobre una postulación
/// (por ejemplo, anular elegibilidad fuera de NO_ELEGIBLE / REGLA_ELEGIBILIDAD).
/// </summary>
public sealed class TransicionPostulacionInvalidaException : DomainException
{
    public const string CodigoError = "TRANSICION_INVALIDA";

    public TransicionPostulacionInvalidaException(string? mensaje = null)
        : base(
            CodigoError,
            409,
            string.IsNullOrWhiteSpace(mensaje)
                ? "La transición de estado solicitada no es válida para el estado actual de la postulación."
                : mensaje)
    {
    }
}
