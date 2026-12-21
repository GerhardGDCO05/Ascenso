using Ascenso.Auditoria.Domain.Reportes.ObjetosValor;

namespace Ascenso.Auditoria.Domain.Reportes.Servicios;

/// <summary>
/// Arma el reporte de impacto de un donante aplicando <c>RN-AUD-02</c>: solo datos
/// agregados, categorías pequeñas agrupadas para que nadie sea identificable, y casos
/// individuales únicamente con consentimiento vigente del becario para ese donante.
/// </summary>
public static class GeneradorReporteImpacto
{
    /// <summary>Mínimo de becarios para mostrar una categoría o un promedio.</summary>
    public const int UmbralAnonimato = 3;

    public const string CategoriaOtros = "OTROS";

    public const string CategoriaSinDato = "SIN_DATO";

    public static ReporteImpactoDonante Generar(
        DatosImpactoDonante datos,
        IReadOnlySet<Guid> becasConConsentimiento,
        DateTimeOffset fechaCorte)
    {
        ArgumentNullException.ThrowIfNull(datos);
        ArgumentNullException.ThrowIfNull(becasConConsentimiento);

        var becas = datos.Becas.DistinctBy(b => b.BecaId).ToList();
        var promedios = becas.Where(b => b.UltimoPromedioAcademico is not null).Select(b => b.UltimoPromedioAcademico!.Value).ToList();

        var monedas = datos.Aportes.Select(a => a.Moneda).Union(datos.Desembolsos.Select(d => d.Moneda)).Order(StringComparer.Ordinal);
        var ejecucion = monedas
            .Select(moneda => new EjecucionMoneda(
                moneda,
                datos.Aportes.Where(a => a.Moneda == moneda).Sum(a => a.Monto),
                datos.Desembolsos.Where(d => d.Moneda == moneda).Sum(d => d.Monto)))
            .ToList();

        var casos = becas
            .Where(b => becasConConsentimiento.Contains(b.BecaId))
            .OrderBy(b => b.BecaId)
            .Select(b => new CasoIndividualConsentido(
                b.BecaId, b.ProgramaBecaId, b.UniversidadAliadaId, b.CarreraId, b.RangoIngresoFamiliar, b.UltimoPromedioAcademico, b.Activa))
            .ToList();

        return new ReporteImpactoDonante(
            datos.DonanteId,
            datos.ProgramasFinanciados.Distinct().Order().ToList(),
            becas.Count,
            becas.Count(b => b.Activa),
            becas.Count(b => !b.Activa),
            ejecucion,
            Agrupar(becas.Select(b => b.CarreraId?.ToString())),
            Agrupar(becas.Select(b => b.UniversidadAliadaId?.ToString())),
            Agrupar(becas.Select(b => b.RangoIngresoFamiliar)),
            promedios.Count >= UmbralAnonimato ? decimal.Round(promedios.Average(), 2) : null,
            promedios.Count,
            casos,
            fechaCorte);
    }

    /// <summary>
    /// Cuenta becarios por categoría y agrupa en <c>OTROS</c> las categorías con menos
    /// becarios que <see cref="UmbralAnonimato"/>.
    /// </summary>
    public static IReadOnlyList<CeldaAgregada> Agrupar(IEnumerable<string?> categorias)
    {
        ArgumentNullException.ThrowIfNull(categorias);

        var conteos = categorias
            .GroupBy(c => c ?? CategoriaSinDato, StringComparer.Ordinal)
            .Select(g => new CeldaAgregada(g.Key, g.LongCount()))
            .ToList();

        var visibles = conteos.Where(c => c.Becarios >= UmbralAnonimato).OrderByDescending(c => c.Becarios).ThenBy(c => c.Categoria, StringComparer.Ordinal).ToList();
        var otros = conteos.Where(c => c.Becarios < UmbralAnonimato).Sum(c => c.Becarios);
        if (otros > 0)
        {
            visibles.Add(new CeldaAgregada(CategoriaOtros, otros));
        }

        return visibles;
    }
}
