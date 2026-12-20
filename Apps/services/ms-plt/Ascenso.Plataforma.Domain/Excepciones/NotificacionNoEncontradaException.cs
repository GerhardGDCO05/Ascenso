namespace Ascenso.Plataforma.Domain.Excepciones;

/// <summary>
/// Se lanza cuando una notificación no existe o no pertenece al usuario autenticado.
/// </summary>
public sealed class NotificacionNoEncontradaException : DomainException
{
    public const string CodigoError = "NOTIFICACION_NO_ENCONTRADA";

    public NotificacionNoEncontradaException(Guid notificacionId)
        : base(CodigoError, 404, $"No se encontró la notificación '{notificacionId}'.")
    {
        NotificacionId = notificacionId;
    }

    public Guid NotificacionId { get; }
}
