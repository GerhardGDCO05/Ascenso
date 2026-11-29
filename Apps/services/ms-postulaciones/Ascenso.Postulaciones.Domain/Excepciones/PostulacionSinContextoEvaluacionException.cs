namespace Ascenso.Postulaciones.Domain.Excepciones;

/// <summary>
/// Se produce cuando no existe contexto local de evaluación para la postulación indicada.
/// </summary>
public sealed class PostulacionSinContextoEvaluacionException : ExcepcionReglaNegocio
{
    public const string CodigoError = "POSTULACION_SIN_CONTEXTO_EVALUACION";

    public PostulacionSinContextoEvaluacionException(string? mensaje = null)
        : base(
            CodigoError,
            string.IsNullOrWhiteSpace(mensaje)
                ? "La postulación indicada no cuenta con contexto de evaluación registrado."
                : mensaje,
            404)
    {
    }
}
