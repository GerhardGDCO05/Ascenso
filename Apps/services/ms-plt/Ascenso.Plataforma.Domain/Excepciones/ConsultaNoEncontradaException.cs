namespace Ascenso.Plataforma.Domain.Excepciones;

/// <summary>
/// Se produce cuando la consulta solicitada o el mensaje de referencia no existe (HTTP 404).
/// </summary>
public sealed class ConsultaNoEncontradaException : DomainException
{
    public const string CodigoError = "CONSULTA_NO_ENCONTRADA";

    public ConsultaNoEncontradaException(Guid consultaId)
        : base(CodigoError, 404, $"No se encontró la consulta '{consultaId}'.")
    {
        ConsultaId = consultaId;
    }

    public ConsultaNoEncontradaException(string mensaje)
        : base(CodigoError, 404, string.IsNullOrWhiteSpace(mensaje) ? "No se encontró la consulta solicitada." : mensaje)
    {
    }

    public Guid? ConsultaId { get; }
}
