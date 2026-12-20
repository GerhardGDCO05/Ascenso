namespace Ascenso.Postulaciones.Domain.Excepciones;

/// <summary>
/// Se produce cuando un coordinador con conflicto de interés declarado intenta
/// aprobar, rechazar o reabrir documentos de una postulación (RN-POS-08 / RF-39).
/// </summary>
public sealed class CoordinadorConConflictoInteresException : DomainException
{
    public const string CodigoError = "COORDINADOR_CON_CONFLICTO_INTERES";

    public CoordinadorConConflictoInteresException(string? mensaje = null)
        : base(
            CodigoError,
            409,
            string.IsNullOrWhiteSpace(mensaje)
                ? "El coordinador tiene un conflicto de interés declarado sobre esta postulación y no puede intervenir en su revisión documental."
                : mensaje)
    {
    }
}
