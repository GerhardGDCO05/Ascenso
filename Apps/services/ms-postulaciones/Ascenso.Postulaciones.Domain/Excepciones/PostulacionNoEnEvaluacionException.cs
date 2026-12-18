namespace Ascenso.Postulaciones.Domain.Excepciones;

/// <summary>
/// Se produce cuando se intenta asignar evaluadores o autorizar una excepción de evaluador único
/// sobre una postulación que no se encuentra en estado EN_EVALUACION (RN-POS-04).
/// </summary>
public sealed class PostulacionNoEnEvaluacionException : DomainException
{
    public const string CodigoError = "POSTULACION_NO_EN_EVALUACION";

    public PostulacionNoEnEvaluacionException(string? mensaje = null)
        : base(
            CodigoError,
            409,
            string.IsNullOrWhiteSpace(mensaje)
                ? "La postulación debe encontrarse en estado EN_EVALUACION para realizar esta operación."
                : mensaje)
    {
    }
}
