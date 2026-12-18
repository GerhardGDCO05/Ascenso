namespace Ascenso.Plataforma.Domain.Excepciones;

/// <summary>
/// Se lanza cuando los datos para construir o actualizar una comunicación del comité evaluador son inválidos.
/// </summary>
public sealed class NotificacionComiteInvalidaException : DomainException
{
    public const string CodigoError = "NOTIFICACION_COMITE_INVALIDA";

    public NotificacionComiteInvalidaException(string mensaje)
        : base(CodigoError, 400, mensaje)
    {
    }
}
