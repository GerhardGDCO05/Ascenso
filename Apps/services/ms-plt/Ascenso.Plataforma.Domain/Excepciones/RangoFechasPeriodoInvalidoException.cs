namespace Ascenso.Plataforma.Domain.Excepciones;

/// <summary>
/// El rango de fechas del periodo académico no cumple fechaInicio &lt; fechaFin (HTTP 400).
/// </summary>
public sealed class RangoFechasPeriodoInvalidoException : DomainException
{
    public const string CodigoError = "RANGO_FECHAS_PERIODO_INVALIDO";

    public RangoFechasPeriodoInvalidoException(string? mensaje = null)
        : base(
            CodigoError,
            400,
            string.IsNullOrWhiteSpace(mensaje)
                ? "La fecha de inicio del periodo académico debe ser estrictamente anterior a la fecha de fin."
                : mensaje)
    {
    }
}
