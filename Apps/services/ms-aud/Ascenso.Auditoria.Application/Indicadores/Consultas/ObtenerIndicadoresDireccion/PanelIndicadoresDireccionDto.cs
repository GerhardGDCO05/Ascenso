using Ascenso.Auditoria.Domain.Indicadores.Agregados;
using Ascenso.Auditoria.Domain.Indicadores.Entidades;

namespace Ascenso.Auditoria.Application.Indicadores.Consultas.ObtenerIndicadoresDireccion;

/// <summary>
/// Respuesta completa de <c>GET /api/v1/indicadores/direccion</c> (RF-40 / HU 40.1).
/// No expone nombres, cédulas, ingresos familiares ni PII (<c>RN-AUD-02</c>).
/// </summary>
public sealed record PanelIndicadoresDireccionDto(
    ResumenGlobalIndicadoresDireccionDto ResumenGlobal,
    IReadOnlyList<IndicadorDireccionItemDto> Indicadores,
    FiltrosIndicadoresDireccionDto FiltrosAplicados)
{
    /// <summary>
    /// Construye la respuesta completa calculando el resumen global agregado desde el desglose
    /// por programa y periodo con ordenamiento determinista.
    /// </summary>
    public static PanelIndicadoresDireccionDto Construir(
        IReadOnlyList<IndicadorDireccionItemDto> indicadores,
        FiltrosIndicadoresDireccionDto filtrosAplicados)
    {
        ArgumentNullException.ThrowIfNull(indicadores);
        ArgumentNullException.ThrowIfNull(filtrosAplicados);

        var itemsOrdenados = indicadores
            .OrderBy(i => i.PeriodoAcademicoId)
            .ThenBy(i => i.ProgramaBecaId)
            .Select(i => i with
            {
                PresupuestosPorMoneda = i.PresupuestosPorMoneda
                    .OrderBy(p => p.Moneda, StringComparer.Ordinal)
                    .ToList(),
            })
            .ToList();

        var totalRecibidos = itemsOrdenados.Sum(i => (long)i.PostulantesRecibidos);
        var totalActivos = itemsOrdenados.Sum(i => (long)i.PostulantesActivosCiclo);
        var totalBecasActivadas = itemsOrdenados.Sum(i => (long)i.BecasActivadas);
        var totalEnRiesgo = itemsOrdenados.Sum(i => (long)i.BecariosEnRiesgoIncumplimiento);
        var tasaGlobal = IndicadorDireccion.CalcularTasaAprobacion(totalBecasActivadas, totalRecibidos);

        var totalesFinancieros = itemsOrdenados
            .SelectMany(i => i.PresupuestosPorMoneda)
            .GroupBy(p => p.Moneda, StringComparer.Ordinal)
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(grupo =>
            {
                var gestionado = Redondear(grupo.Sum(p => p.PresupuestoGestionado));
                var ejecutado = Redondear(grupo.Sum(p => p.PresupuestoEjecutado));
                var comprometido = Redondear(grupo.Sum(p => p.PresupuestoComprometido));
                var disponible = Redondear(grupo.Sum(p => p.PresupuestoDisponible));
                var porcentaje = IndicadorDireccionPresupuesto.CalcularPorcentajeEjecutado(ejecutado, gestionado);

                return new PresupuestoIndicadorMonedaDto(
                    grupo.Key,
                    gestionado,
                    ejecutado,
                    comprometido,
                    disponible,
                    porcentaje);
            })
            .ToList();

        DateTimeOffset? ultimaActualizacion = itemsOrdenados.Count == 0
            ? null
            : itemsOrdenados.Max(i => i.UltimaActualizacionTiempoRealUtc);

        var resumenGlobal = new ResumenGlobalIndicadoresDireccionDto(
            totalRecibidos,
            totalActivos,
            totalBecasActivadas,
            tasaGlobal,
            totalEnRiesgo,
            totalesFinancieros,
            ultimaActualizacion);

        return new PanelIndicadoresDireccionDto(resumenGlobal, itemsOrdenados, filtrosAplicados);
    }

    private static decimal Redondear(decimal valor)
        => decimal.Round(valor, 2, MidpointRounding.AwayFromZero);
}

/// <summary>
/// Resumen ejecutivo global calculado sobre los indicadores coincidentes con los filtros.
/// </summary>
public sealed record ResumenGlobalIndicadoresDireccionDto(
    long PostulantesRecibidos,
    long PostulantesActivosCiclo,
    long BecasActivadas,
    decimal TasaAprobacionPorcentaje,
    long BecariosEnRiesgoIncumplimiento,
    IReadOnlyList<PresupuestoIndicadorMonedaDto> TotalesFinancierosPorMoneda,
    DateTimeOffset? UltimaActualizacionTiempoRealUtc);

/// <summary>
/// Desglose de indicadores por tupla <c>(programaBecaId, periodoAcademicoId)</c>.
/// </summary>
public sealed record IndicadorDireccionItemDto(
    Guid Id,
    Guid ProgramaBecaId,
    Guid PeriodoAcademicoId,
    int PostulantesRecibidos,
    int PostulantesActivosCiclo,
    int BecasActivadas,
    decimal TasaAprobacionPorcentaje,
    int BecariosEnRiesgoIncumplimiento,
    IReadOnlyList<PresupuestoIndicadorMonedaDto> PresupuestosPorMoneda,
    DateTimeOffset UltimaActualizacionTiempoRealUtc);

/// <summary>
/// Totales financieros normalizados para una moneda ISO 4217.
/// </summary>
public sealed record PresupuestoIndicadorMonedaDto(
    string Moneda,
    decimal PresupuestoGestionado,
    decimal PresupuestoEjecutado,
    decimal PresupuestoComprometido,
    decimal PresupuestoDisponible,
    decimal PorcentajeEjecutado);

/// <summary>
/// Eco normalizado de los filtros aplicados en la consulta.
/// </summary>
public sealed record FiltrosIndicadoresDireccionDto(
    Guid? PeriodoAcademicoId,
    Guid? ProgramaBecaId,
    string? Moneda);
