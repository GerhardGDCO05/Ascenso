using Ascenso.Becas.Domain.Ports;

namespace Ascenso.Becas.Api.Controllers.v1;

/// <summary>
/// Resuelve URLs de lectura para respuestas HTTP sin tumbar listados o detalles
/// completos cuando un registro histórico contiene una referencia incompatible
/// con el proveedor o bucket activo (por ejemplo, migración de Local a Firebase).
/// </summary>
internal static class ResolvedorUrlLecturaSegura
{
    public static Task<string> ResolverCartaAsync(
        IAlmacenamientoArchivos almacenamiento,
        Guid ofertaId,
        string referencia,
        CancellationToken cancellationToken)
    {
        if (almacenamiento is ILecturaCartaLocal && !string.IsNullOrWhiteSpace(referencia))
        {
            return Task.FromResult($"/api/v1/becas/ofertas/{ofertaId}/carta");
        }

        return ResolverAsync(almacenamiento, referencia, cancellationToken);
    }

    public static async Task<string> ResolverAsync(
        IAlmacenamientoArchivos almacenamiento,
        string referencia,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(referencia))
        {
            return referencia;
        }

        try
        {
            return await almacenamiento.ResolverUrlLecturaAsync(
                referencia,
                cancellationToken);
        }
        catch (ArgumentException)
        {
            return string.Empty;
        }
    }

    public static async Task<string?> ResolverOpcionalAsync(
        IAlmacenamientoArchivos almacenamiento,
        string? referencia,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(referencia))
        {
            return referencia;
        }

        try
        {
            return await almacenamiento.ResolverUrlLecturaAsync(
                referencia,
                cancellationToken);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }
}
