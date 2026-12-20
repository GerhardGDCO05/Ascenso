namespace Ascenso.Postulaciones.Domain.Excepciones;

/// <summary>
/// Se produce cuando el postulante ya envió una postulación previa para la misma convocatoria.
/// </summary>
public sealed class PostulacionDuplicadaException : DomainException
{
    public const string CodigoError = "POSTULACION_DUPLICADA";

    public PostulacionDuplicadaException(string? mensaje = null)
        : base(
            CodigoError,
            409,
            string.IsNullOrWhiteSpace(mensaje)
                ? "Ya existe una postulación enviada para esta convocatoria."
                : mensaje)
    {
    }
}
