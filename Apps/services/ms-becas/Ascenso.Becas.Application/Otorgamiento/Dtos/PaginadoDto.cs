namespace Ascenso.Becas.Application.Otorgamiento.Dtos;

/// <summary>
/// Respuesta paginada estándar para consultas de listado en la capa de aplicación.
/// </summary>
public sealed record PaginadoDto<T>(
    IReadOnlyList<T> Items,
    int Pagina,
    int TamanoPagina,
    int TotalRegistros);
