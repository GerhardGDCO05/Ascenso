namespace Ascenso.Postulaciones.Domain.Excepciones;

/// <summary>
/// Se produce cuando el usuario que intenta designar un delegado es el coordinador declarante
/// o presenta un conflicto de interés declarado sobre la postulación (RN-POS-06).
/// </summary>
public sealed class ConflictoInteresDecisorDelegacionException : ExcepcionReglaNegocio
{
    public const string CodigoError = "CONFLICTO_INTERES_DECISOR";

    public ConflictoInteresDecisorDelegacionException(string? mensaje = null)
        : base(
            CodigoError,
            string.IsNullOrWhiteSpace(mensaje)
                ? "El usuario no puede asignar un delegado porque presenta un conflicto de interés sobre esta postulación."
                : mensaje,
            403)
    {
    }
}
