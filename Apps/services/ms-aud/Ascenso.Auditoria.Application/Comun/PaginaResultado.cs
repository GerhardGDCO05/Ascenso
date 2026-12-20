namespace Ascenso.Auditoria.Application.Comun;

/// <summary>
/// Página de resultados de una consulta paginada.
/// </summary>
public sealed record PaginaResultado<T>(
    IReadOnlyList<T> Elementos,
    int Pagina,
    int TamanoPagina,
    long TotalElementos)
{
    public int TotalPaginas => TamanoPagina == 0 ? 0 : (int)Math.Ceiling(TotalElementos / (double)TamanoPagina);
}
