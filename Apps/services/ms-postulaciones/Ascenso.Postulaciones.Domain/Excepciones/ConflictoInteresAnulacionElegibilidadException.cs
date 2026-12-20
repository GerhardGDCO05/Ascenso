namespace Ascenso.Postulaciones.Domain.Excepciones;

/// <summary>
/// Se produce cuando un coordinador o decisor con conflicto de interés declarado intenta
/// anular el dictamen de no elegibilidad de una postulación (RN-POS-06 / RF-39 / HU 4.3).
/// </summary>
public sealed class ConflictoInteresAnulacionElegibilidadException : ExcepcionReglaNegocio
{
    public const string CodigoError = "CONFLICTO_INTERES_ANULACION_ELEGIBILIDAD";

    public ConflictoInteresAnulacionElegibilidadException(string? mensaje = null)
        : base(
            CodigoError,
            string.IsNullOrWhiteSpace(mensaje)
                ? "Tiene un conflicto de interés declarado sobre esta postulación y no puede anular su dictamen de elegibilidad. La acción debe ser ejecutada por un reemplazo delegado."
                : mensaje,
            403)
    {
    }
}
