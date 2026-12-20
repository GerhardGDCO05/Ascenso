namespace Ascenso.Plataforma.Domain.Excepciones;

/// <summary>
/// Se produce cuando el microservicio dueño de la postulación o beca no responde (fail-closed, HTTP 503).
/// </summary>
public sealed class ServicioReferenciasNoDisponibleException : DomainException
{
    public const string CodigoError = "SERVICIO_REFERENCIAS_NO_DISPONIBLE";

    public ServicioReferenciasNoDisponibleException(string? mensaje = null)
        : base(
            CodigoError,
            503,
            string.IsNullOrWhiteSpace(mensaje)
                ? "No fue posible verificar la titularidad del expediente en este momento."
                : mensaje)
    {
    }
}
