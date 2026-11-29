namespace Ascenso.Postulaciones.Domain.Excepciones;

/// <summary>
/// Se produce cuando se intenta asignar a una postulación un evaluador que tiene un conflicto de interés declarado (RN-POS-04).
/// </summary>
public sealed class EvaluadorConConflictoInteresException : ExcepcionReglaNegocio
{
    public const string CodigoError = "EVALUADOR_CON_CONFLICTO_INTERES";

    public EvaluadorConConflictoInteresException(string? mensaje = null)
        : base(
            CodigoError,
            string.IsNullOrWhiteSpace(mensaje)
                ? "El evaluador indicado presenta un conflicto de interés declarado sobre esta postulación."
                : mensaje,
            422)
    {
    }
}
