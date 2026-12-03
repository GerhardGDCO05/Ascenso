namespace Ascenso.Postulaciones.Domain.Excepciones;

/// <summary>
/// Se produce cuando se intenta iniciar o retomar un borrador en una convocatoria cerrada o fuera de ventana.
/// </summary>
public sealed class ConvocatoriaCerradaException : ExcepcionReglaNegocio
{
    public const string CodigoError = "CONVOCATORIA_CERRADA";

    public ConvocatoriaCerradaException(string? mensaje = null)
        : base(
            CodigoError,
            string.IsNullOrWhiteSpace(mensaje)
                ? "La convocatoria se encuentra cerrada o fuera de su ventana de postulación."
                : mensaje,
            422)
    {
    }
}
