namespace Ascenso.Postulaciones.Domain.Excepciones;

/// <summary>
/// Se produce cuando la convocatoria solicitada no existe o no es visible para el usuario.
/// </summary>
public sealed class ConvocatoriaNoEncontradaException : ExcepcionEntidadNoEncontrada
{
    public new const string CodigoError = "CONVOCATORIA_NO_ENCONTRADA";

    public ConvocatoriaNoEncontradaException(string? mensaje = null)
        : base(
            string.IsNullOrWhiteSpace(mensaje)
                ? "No se encontró la convocatoria solicitada."
                : mensaje,
            CodigoError)
    {
    }
}
