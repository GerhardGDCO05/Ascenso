namespace Ascenso.Postulaciones.Domain.Excepciones;

/// <summary>
/// Se produce cuando no existe el conflicto de interés solicitado o no pertenece a la postulación indicada.
/// </summary>
public sealed class ConflictoInteresNoEncontradoException : ExcepcionReglaNegocio
{
    public const string CodigoError = "CONFLICTO_INTERES_NO_ENCONTRADO";

    public ConflictoInteresNoEncontradoException(string? mensaje = null)
        : base(
            CodigoError,
            string.IsNullOrWhiteSpace(mensaje)
                ? "No se encontró el conflicto de interés solicitado para la postulación indicada."
                : mensaje,
            404)
    {
    }
}
