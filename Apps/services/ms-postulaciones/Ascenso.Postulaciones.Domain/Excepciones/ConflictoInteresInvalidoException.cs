namespace Ascenso.Postulaciones.Domain.Excepciones;

/// <summary>
/// Se produce cuando los datos proporcionados para registrar un conflicto de interés incumplen las invariantes del dominio.
/// </summary>
public sealed class ConflictoInteresInvalidoException : ExcepcionReglaNegocio
{
    public const string CodigoError = "CONFLICTO_INTERES_INVALIDO";

    public ConflictoInteresInvalidoException(string? mensaje = null)
        : base(
            CodigoError,
            string.IsNullOrWhiteSpace(mensaje)
                ? "Los datos del conflicto de interés no son válidos."
                : mensaje,
            422)
    {
    }
}
