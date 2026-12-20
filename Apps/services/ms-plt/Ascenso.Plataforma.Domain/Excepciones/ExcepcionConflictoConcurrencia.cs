namespace Ascenso.Plataforma.Domain.Excepciones;

/// <summary>
/// Conflicto de concurrencia optimista al actualizar un agregado (HTTP 409).
/// </summary>
public sealed class ExcepcionConflictoConcurrencia : DomainException
{
    public const string CodigoError = "CONCURRENCY_CONFLICT";
    public const string CodigoRestriccionUnicidad = "CONFLICTO_UNICIDAD";

    public ExcepcionConflictoConcurrencia(string? mensaje = null, string codigo = CodigoError)
        : base(
            codigo,
            409,
            string.IsNullOrWhiteSpace(mensaje)
                ? "El recurso fue modificado concurrentemente por otra operación. Reintente la solicitud."
                : mensaje)
    {
    }
}
