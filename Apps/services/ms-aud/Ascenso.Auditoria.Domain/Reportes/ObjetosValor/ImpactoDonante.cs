namespace Ascenso.Auditoria.Domain.Reportes.ObjetosValor;

/// <summary>
/// Monto total de una moneda.
/// </summary>
public sealed record MontoPorMoneda(string Moneda, decimal Monto);

/// <summary>
/// Beca de un programa financiado por el donante, tal como la ve la reportería:
/// solo identificadores, dimensiones, rango de ingreso y promedio.
/// </summary>
public sealed record BecaFinanciada(
    Guid BecaId,
    Guid ProgramaBecaId,
    Guid? UniversidadAliadaId,
    Guid? CarreraId,
    string? RangoIngresoFamiliar,
    decimal? UltimoPromedioAcademico,
    bool Activa);

/// <summary>
/// Datos de partida del reporte de impacto de un donante.
/// </summary>
public sealed record DatosImpactoDonante(
    Guid DonanteId,
    IReadOnlyList<Guid> ProgramasFinanciados,
    IReadOnlyList<MontoPorMoneda> Aportes,
    IReadOnlyList<MontoPorMoneda> Desembolsos,
    IReadOnlyList<BecaFinanciada> Becas);

/// <summary>
/// Cantidad de becarios de una categoría del perfil general. Las categorías con menos
/// becarios que el umbral de anonimato se agrupan en <c>OTROS</c>.
/// </summary>
public sealed record CeldaAgregada(string Categoria, long Becarios);

/// <summary>
/// Ejecución presupuestaria de una moneda en los programas financiados.
/// </summary>
public sealed record EjecucionMoneda(string Moneda, decimal TotalAportado, decimal TotalDesembolsado)
{
    public decimal PorcentajeEjecucion => TotalAportado == 0
        ? 0
        : decimal.Round(TotalDesembolsado * 100 / TotalAportado, 2);
}

/// <summary>
/// Caso individual incluido porque el becario dio su consentimiento vigente al donante.
/// Nunca incluye el ingreso exacto, solo el rango.
/// </summary>
public sealed record CasoIndividualConsentido(
    Guid BecaId,
    Guid ProgramaBecaId,
    Guid? UniversidadAliadaId,
    Guid? CarreraId,
    string? RangoIngresoFamiliar,
    decimal? UltimoPromedioAcademico,
    bool Activa);

/// <summary>
/// Reporte de impacto para un donante (RF-33): número de becarios, perfil general,
/// ejecución presupuestaria y resultados académicos agregados.
/// </summary>
public sealed record ReporteImpactoDonante(
    Guid DonanteId,
    IReadOnlyList<Guid> ProgramasFinanciados,
    long NumeroBecariosFinanciados,
    long BecariosActivos,
    long BecasFinalizadas,
    IReadOnlyList<EjecucionMoneda> Ejecucion,
    IReadOnlyList<CeldaAgregada> DistribucionPorCarrera,
    IReadOnlyList<CeldaAgregada> DistribucionPorUniversidad,
    IReadOnlyList<CeldaAgregada> DistribucionPorRangoIngreso,
    decimal? PromedioAcademicoGeneral,
    long BecariosConPromedio,
    IReadOnlyList<CasoIndividualConsentido> CasosIndividuales,
    DateTimeOffset FechaCorte)
{
    public bool IncluyeCasosIndividualesConConsentimiento => CasosIndividuales.Count > 0;
}
