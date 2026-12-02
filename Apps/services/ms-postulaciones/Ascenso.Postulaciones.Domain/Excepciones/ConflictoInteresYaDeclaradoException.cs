namespace Ascenso.Postulaciones.Domain.Excepciones;

/// <summary>
/// Se produce cuando un usuario intenta declarar más de un conflicto de interés sobre la misma postulación (RN-POS-06).
/// </summary>
public sealed class ConflictoInteresYaDeclaradoException : ExcepcionReglaNegocio
{
    public const string CodigoError = "CONFLICTO_INTERES_YA_DECLARADO";

    public ConflictoInteresYaDeclaradoException(string? mensaje = null)
        : base(
            CodigoError,
            string.IsNullOrWhiteSpace(mensaje)
                ? "El usuario ya declaró un conflicto de interés sobre esta postulación."
                : mensaje,
            409)
    {
    }
}
