namespace Ascenso.Postulaciones.Domain.Excepciones;

/// <summary>
/// Se produce cuando un evaluador intenta declarar un conflicto de interés sin tener una asignación vigente sobre la postulación.
/// </summary>
public sealed class EvaluadorSinAsignacionVigenteException : ExcepcionReglaNegocio
{
    public const string CodigoError = "EVALUADOR_SIN_ASIGNACION_VIGENTE";

    public EvaluadorSinAsignacionVigenteException(string? mensaje = null)
        : base(
            CodigoError,
            string.IsNullOrWhiteSpace(mensaje)
                ? "El evaluador no cuenta con una asignación vigente sobre la postulación indicada."
                : mensaje,
            422)
    {
    }
}
