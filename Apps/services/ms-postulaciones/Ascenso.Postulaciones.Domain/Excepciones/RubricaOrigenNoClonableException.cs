namespace Ascenso.Postulaciones.Domain.Excepciones;

/// <summary>
/// Se produce cuando se intenta clonar una rúbrica de evaluación que aún está en borrador.
/// </summary>
public sealed class RubricaOrigenNoClonableException : ExcepcionReglaNegocio
{
    public const string CodigoError = "RUBRICA_ORIGEN_NO_CLONABLE";

    public RubricaOrigenNoClonableException(string? mensaje = null)
        : base(
            CodigoError,
            string.IsNullOrWhiteSpace(mensaje)
                ? "Solo se puede clonar una rúbrica en estado publicada o bloqueada; la rúbrica origen está en borrador."
                : mensaje,
            422)
    {
    }
}
