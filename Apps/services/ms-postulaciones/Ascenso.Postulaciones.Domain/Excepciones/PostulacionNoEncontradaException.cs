namespace Ascenso.Postulaciones.Domain.Excepciones;

/// <summary>
/// Se produce cuando no existe una postulación oficial accesible para el postulante autenticado.
/// </summary>
public sealed class PostulacionNoEncontradaException : DomainException
{
    public const string CodigoError = "POSTULACION_NO_ENCONTRADA";

    public PostulacionNoEncontradaException(string? mensaje = null)
        : base(
            CodigoError,
            404,
            string.IsNullOrWhiteSpace(mensaje)
                ? "La postulación solicitada no existe o no pertenece al postulante autenticado."
                : mensaje)
    {
    }
}
