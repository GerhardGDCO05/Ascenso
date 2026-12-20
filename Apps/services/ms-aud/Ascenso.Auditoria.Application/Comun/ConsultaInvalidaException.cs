namespace Ascenso.Auditoria.Application.Comun;

/// <summary>
/// Parámetros de consulta inválidos (filtros o paginación). Se traduce a <c>400</c>.
/// </summary>
public sealed class ConsultaInvalidaException : Exception
{
    public const string CodigoError = "CONSULTA_INVALIDA";

    public ConsultaInvalidaException()
    {
    }

    public ConsultaInvalidaException(string message)
        : base(message)
    {
    }

    public ConsultaInvalidaException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
