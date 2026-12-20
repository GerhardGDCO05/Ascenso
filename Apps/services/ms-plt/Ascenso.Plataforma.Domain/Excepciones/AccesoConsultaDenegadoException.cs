namespace Ascenso.Plataforma.Domain.Excepciones;

/// <summary>
/// Se produce cuando un usuario intenta acceder, crear o enviar mensajes en una consulta o expediente ajeno (HTTP 403).
/// </summary>
public sealed class AccesoConsultaDenegadoException : DomainException
{
    public const string CodigoError = "ACCESO_CONSULTA_DENEGADO";

    public AccesoConsultaDenegadoException(string? mensaje = null)
        : base(
            CodigoError,
            403,
            string.IsNullOrWhiteSpace(mensaje)
                ? "No tiene permisos para acceder a esta consulta o expediente."
                : mensaje)
    {
    }
}
