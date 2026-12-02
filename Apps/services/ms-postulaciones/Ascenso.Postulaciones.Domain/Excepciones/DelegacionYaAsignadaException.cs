namespace Ascenso.Postulaciones.Domain.Excepciones;

/// <summary>
/// Se produce cuando se intenta asignar un delegado a un conflicto de interés que ya fue delegado.
/// </summary>
public sealed class DelegacionYaAsignadaException : ExcepcionReglaNegocio
{
    public const string CodigoError = "DELEGACION_YA_ASIGNADA";

    public DelegacionYaAsignadaException(string? mensaje = null)
        : base(
            CodigoError,
            string.IsNullOrWhiteSpace(mensaje)
                ? "El conflicto de interés ya cuenta con un delegado asignado."
                : mensaje,
            409)
    {
    }
}
