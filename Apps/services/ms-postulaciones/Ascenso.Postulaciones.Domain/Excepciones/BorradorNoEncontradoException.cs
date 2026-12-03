namespace Ascenso.Postulaciones.Domain.Excepciones;

/// <summary>
/// Se produce cuando el borrador de postulación solicitado no existe o no pertenece al postulante autenticado.
/// </summary>
public sealed class BorradorNoEncontradoException : ExcepcionEntidadNoEncontrada
{
    public new const string CodigoError = "BORRADOR_NO_ENCONTRADO";

    public BorradorNoEncontradoException(string? mensaje = null)
        : base(
            string.IsNullOrWhiteSpace(mensaje)
                ? "No se encontró el borrador de postulación solicitado."
                : mensaje,
            CodigoError)
    {
    }
}
