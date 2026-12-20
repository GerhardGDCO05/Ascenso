namespace Ascenso.Postulaciones.Domain.Excepciones;

/// <summary>
/// Se produce cuando la solicitud incumple la regla de no doble beneficio (DEC-05).
/// </summary>
public sealed class DobleBeneficioException : ExcepcionReglaNegocio
{
    public const string CodigoError = "DOBLE_BENEFICIO";

    public DobleBeneficioException(string? mensaje = null)
        : base(
            CodigoError,
            string.IsNullOrWhiteSpace(mensaje)
                ? "No es posible iniciar la postulación por incumplimiento de la regla de no doble beneficio."
                : mensaje,
            422)
    {
    }
}
