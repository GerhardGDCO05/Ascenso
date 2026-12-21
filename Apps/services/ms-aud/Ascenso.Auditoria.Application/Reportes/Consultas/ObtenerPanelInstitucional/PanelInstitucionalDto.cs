namespace Ascenso.Auditoria.Application.Reportes.Consultas.ObtenerPanelInstitucional;

/// <summary>
/// Filtros multidimensionales del panel de Dirección (HU-34A).
/// </summary>
public sealed record FiltroPanelInstitucional(
    Guid? PeriodoAcademicoId,
    Guid? UniversidadAliadaId,
    Guid? CarreraId,
    Guid? ProgramaBecaId);

/// <summary>
/// Indicadores globales de la Fundación para el panel de Dirección (HU-34A).
/// </summary>
public sealed record PanelInstitucionalDto(
    long TotalPostulantes,
    long BecariosActivos,
    IReadOnlyList<BalancePresupuestarioDto> Balances,
    IReadOnlyList<MetricaProgramaDto> PorPrograma,
    DateTimeOffset FechaCorte);

/// <summary>
/// Balance entre el presupuesto asignado y lo desembolsado, por moneda.
/// </summary>
public sealed record BalancePresupuestarioDto(
    string Moneda,
    decimal PresupuestoAsignado,
    decimal MontoDesembolsado)
{
    public decimal SaldoPorEjecutar => PresupuestoAsignado - MontoDesembolsado;

    public decimal PorcentajeEjecutado => PresupuestoAsignado == 0
        ? 0
        : decimal.Round(MontoDesembolsado * 100 / PresupuestoAsignado, 2);
}

/// <summary>
/// Desglose por programa para los gráficos del panel.
/// </summary>
public sealed record MetricaProgramaDto(
    Guid ProgramaBecaId,
    long Postulantes,
    long BecariosActivos);
