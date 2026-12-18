namespace Ascenso.Plataforma.Domain.Comunicaciones.Enums;

/// <summary>
/// Estado del envío externo (correo electrónico) asociado a una notificación.
/// </summary>
public enum EstadoEnvioNotificacion
{
    Pendiente = 1,
    Enviada = 2,
    Fallida = 3
}
