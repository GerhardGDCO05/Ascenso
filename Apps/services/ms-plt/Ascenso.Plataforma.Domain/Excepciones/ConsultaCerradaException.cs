namespace Ascenso.Plataforma.Domain.Excepciones;

/// <summary>
/// Se produce cuando se intenta enviar un mensaje en una consulta que ya se encuentra cerrada (HTTP 409).
/// </summary>
public sealed class ConsultaCerradaException : DomainException
{
    public const string CodigoError = "CONSULTA_CERRADA";

    public ConsultaCerradaException(Guid consultaId)
        : base(CodigoError, 409, $"La consulta '{consultaId}' se encuentra cerrada y no admite nuevos mensajes.")
    {
        ConsultaId = consultaId;
    }

    public Guid ConsultaId { get; }
}
