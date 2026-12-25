using Ascenso.Auditoria.Application.Indicadores.Consultas.ObtenerIndicadoresDireccion;

namespace Ascenso.Auditoria.Application.Indicadores.Puertos;

/// <summary>
/// Filtros normalizados para consultar el panel de indicadores de Dirección (RF-40).
/// </summary>
public sealed record FiltroIndicadoresDireccion(
    Guid? PeriodoAcademicoId,
    Guid? ProgramaBecaId,
    string? Moneda);

/// <summary>
/// Puerto de solo lectura del panel de indicadores de Dirección (RF-40).
/// </summary>
public interface IIndicadoresDireccionLectura
{
    Task<PanelIndicadoresDireccionDto> ObtenerPanelAsync(
        FiltroIndicadoresDireccion filtro,
        CancellationToken cancellationToken = default);
}
