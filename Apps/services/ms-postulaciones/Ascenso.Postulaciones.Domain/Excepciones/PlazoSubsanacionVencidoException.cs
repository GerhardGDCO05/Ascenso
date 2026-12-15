namespace Ascenso.Postulaciones.Domain.Excepciones;

/// <summary>
/// Se produce cuando el postulante intenta subir una corrección documental
/// después de vencida la fecha límite de subsanación.
/// </summary>
public sealed class PlazoSubsanacionVencidoException : DomainException
{
    public const string CodigoError = "PLAZO_SUBSANACION_VENCIDO";

    public PlazoSubsanacionVencidoException(string? mensaje = null)
        : base(
            CodigoError,
            409,
            string.IsNullOrWhiteSpace(mensaje)
                ? "El plazo límite para subsanar este documento ha vencido."
                : mensaje)
    {
    }
}
