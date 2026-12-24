namespace Ascenso.Programas.Domain.Excepciones;

/// <summary>
/// Se lanza cuando un actor no global intenta operar sobre una convocatoria de un programa
/// fuera de su alcance autorizado.
/// </summary>
public sealed class ProgramaNoAutorizadoConvocatoriaException : DomainException
{
    public const string CodigoError = "PROGRAMA_NO_AUTORIZADO";

    public ProgramaNoAutorizadoConvocatoriaException(string? mensaje = null)
        : base(
            CodigoError,
            403,
            string.IsNullOrWhiteSpace(mensaje)
                ? "No tienes alcance autorizado sobre el programa de becas solicitado."
                : mensaje)
    {
    }
}
