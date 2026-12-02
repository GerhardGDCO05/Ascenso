namespace Ascenso.Postulaciones.Domain.Excepciones;

/// <summary>
/// Se produce cuando un evaluador intenta declarar un conflicto de interés sobre una postulación
/// cuya consolidación de ranking ya está confirmada o posee una decisión formal de caso límite.
/// </summary>
public sealed class ConsolidacionCerradaException : ExcepcionReglaNegocio
{
    public const string CodigoError = "CONSOLIDACION_CERRADA";

    public ConsolidacionCerradaException(string? mensaje = null)
        : base(
            CodigoError,
            string.IsNullOrWhiteSpace(mensaje)
                ? "No es posible declarar conflicto de interés porque la consolidación del ranking ya está cerrada."
                : mensaje,
            409)
    {
    }
}
