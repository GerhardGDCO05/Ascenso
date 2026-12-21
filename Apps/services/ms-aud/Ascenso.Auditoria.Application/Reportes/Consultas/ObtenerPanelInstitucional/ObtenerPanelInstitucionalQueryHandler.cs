using Ascenso.Auditoria.Application.Reportes.Puertos;

namespace Ascenso.Auditoria.Application.Reportes.Consultas.ObtenerPanelInstitucional;

/// <summary>
/// Devuelve los indicadores del panel de Dirección con su fecha de corte.
/// </summary>
public sealed class ObtenerPanelInstitucionalQueryHandler
{
    private readonly IReporteInstitucionalLectura _lectura;
    private readonly TimeProvider _timeProvider;

    public ObtenerPanelInstitucionalQueryHandler(IReporteInstitucionalLectura lectura, TimeProvider timeProvider)
    {
        _lectura = lectura ?? throw new ArgumentNullException(nameof(lectura));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public Task<PanelInstitucionalDto> HandleAsync(
        ObtenerPanelInstitucionalQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        return _lectura.ObtenerPanelAsync(
            new FiltroPanelInstitucional(
                query.PeriodoAcademicoId,
                query.UniversidadAliadaId,
                query.CarreraId,
                query.ProgramaBecaId),
            _timeProvider.GetUtcNow(),
            cancellationToken);
    }
}
