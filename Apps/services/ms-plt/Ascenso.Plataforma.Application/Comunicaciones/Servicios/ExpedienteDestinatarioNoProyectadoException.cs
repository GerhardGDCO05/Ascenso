namespace Ascenso.Plataforma.Application.Comunicaciones.Servicios;

/// <summary>
/// Se lanza cuando un evento que solo trae el identificador del expediente llega antes que el evento
/// que proyecta su titular. Es transitoria: el bus reintenta el mensaje hasta que la proyección exista.
/// </summary>
public sealed class ExpedienteDestinatarioNoProyectadoException : Exception
{
    public ExpedienteDestinatarioNoProyectadoException()
    {
    }

    public ExpedienteDestinatarioNoProyectadoException(string message)
        : base(message)
    {
    }

    public ExpedienteDestinatarioNoProyectadoException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
