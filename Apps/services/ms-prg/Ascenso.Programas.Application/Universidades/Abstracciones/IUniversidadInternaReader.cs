using Ascenso.Programas.Domain.Universidades.Agregados;

namespace Ascenso.Programas.Application.Universidades.Abstracciones;

/// <summary>
/// Puerto de lectura para exponer el catálogo interno de universidades aliadas hacia otros microservicios.
/// </summary>
public interface IUniversidadInternaReader
{
    Task<IReadOnlyList<UniversidadAliada>> ObtenerActivasConConveniosYCarrerasAsync(
        CancellationToken cancellationToken = default);

    Task<UniversidadAliada?> ObtenerPorIdConConveniosYCarrerasAsync(
        Guid universidadAliadaId,
        CancellationToken cancellationToken = default);
}
