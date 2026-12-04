namespace Ascenso.Postulaciones.Domain.Excepciones;

/// <summary>
/// Se produce cuando se intenta asignar un delegado sobre un conflicto de interés que no corresponde a un coordinador.
/// </summary>
public sealed class ConflictoNoRequiereDelegacionException : ExcepcionReglaNegocio
{
    public const string CodigoError = "CONFLICTO_NO_REQUIERE_DELEGACION";

    public ConflictoNoRequiereDelegacionException(string? mensaje = null)
        : base(
            CodigoError,
            string.IsNullOrWhiteSpace(mensaje)
                ? "El conflicto de interés indicado no requiere asignación de delegado."
                : mensaje,
            422)
    {
    }
}
