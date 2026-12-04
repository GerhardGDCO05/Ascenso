namespace Ascenso.Postulaciones.Domain.Excepciones;

/// <summary>
/// Se produce cuando el usuario decisor tiene un conflicto de interés declarado sobre la postulación
/// al intentar autorizar una excepción de evaluador único (RN-POS-06).
/// </summary>
public sealed class ConflictoInteresDecisorExcepcionEvaluadorUnicoException : ExcepcionReglaNegocio
{
    public const string CodigoError = "CONFLICTO_INTERES_DECISOR";

    public ConflictoInteresDecisorExcepcionEvaluadorUnicoException(string? mensaje = null)
        : base(
            CodigoError,
            string.IsNullOrWhiteSpace(mensaje)
                ? "El usuario decisor presenta un conflicto de interés declarado sobre la postulación."
                : mensaje,
            403)
    {
    }
}
