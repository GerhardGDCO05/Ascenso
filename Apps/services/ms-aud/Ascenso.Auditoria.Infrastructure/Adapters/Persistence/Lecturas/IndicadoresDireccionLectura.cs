using Ascenso.Auditoria.Application.Indicadores.Consultas.ObtenerIndicadoresDireccion;
using Ascenso.Auditoria.Application.Indicadores.Puertos;
using Ascenso.Auditoria.Domain.Indicadores.Entidades;
using Ascenso.Auditoria.Infrastructure.Adapters.Reporteria;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Lecturas;

/// <summary>
/// Lectura aislada en modo solo lectura de <c>audit.indicador_direccion</c> y
/// <c>audit.indicador_direccion_presupuesto</c> usando exclusivamente <see cref="FabricaContextoReportes"/>
/// (<c>AsNoTracking</c>, pool dedicado, sin pasar por <see cref="CorteReporteInstitucional"/> ni su semáforo).
/// </summary>
public sealed class IndicadoresDireccionLectura : IIndicadoresDireccionLectura
{
    private readonly FabricaContextoReportes _fabricaContextoReportes;

    public IndicadoresDireccionLectura(FabricaContextoReportes fabricaContextoReportes)
    {
        _fabricaContextoReportes = fabricaContextoReportes
            ?? throw new ArgumentNullException(nameof(fabricaContextoReportes));
    }

    public async Task<PanelIndicadoresDireccionDto> ObtenerPanelAsync(
        FiltroIndicadoresDireccion filtro,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filtro);

        await using var dbContext = _fabricaContextoReportes.Crear();

        var consultaIndicadores = dbContext.IndicadoresDireccion.AsNoTracking();
        if (filtro.PeriodoAcademicoId is { } periodoId)
        {
            consultaIndicadores = consultaIndicadores.Where(i => i.PeriodoAcademicoId == periodoId);
        }

        if (filtro.ProgramaBecaId is { } programaId)
        {
            consultaIndicadores = consultaIndicadores.Where(i => i.ProgramaBecaId == programaId);
        }

        var indicadores = await consultaIndicadores
            .OrderBy(i => i.PeriodoAcademicoId)
            .ThenBy(i => i.ProgramaBecaId)
            .ToListAsync(cancellationToken);

        var filtrosAplicados = new FiltrosIndicadoresDireccionDto(
            filtro.PeriodoAcademicoId,
            filtro.ProgramaBecaId,
            filtro.Moneda);

        if (indicadores.Count == 0)
        {
            return PanelIndicadoresDireccionDto.Construir([], filtrosAplicados);
        }

        var idsIndicadores = indicadores.Select(i => i.Id).ToList();
        var consultaPresupuestos = dbContext.IndicadoresDireccionPresupuesto
            .AsNoTracking()
            .Where(p => idsIndicadores.Contains(p.IndicadorDireccionId));

        if (!string.IsNullOrWhiteSpace(filtro.Moneda))
        {
            consultaPresupuestos = consultaPresupuestos.Where(p => p.Moneda == filtro.Moneda);
        }

        var presupuestos = await consultaPresupuestos
            .OrderBy(p => p.Moneda)
            .ToListAsync(cancellationToken);

        var presupuestosPorIndicador = presupuestos
            .GroupBy(p => p.IndicadorDireccionId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var items = indicadores.Select(indicador =>
        {
            var filasPresupuesto = presupuestosPorIndicador.GetValueOrDefault(indicador.Id) ?? [];
            var presupuestosDto = filasPresupuesto
                .Select(p => new PresupuestoIndicadorMonedaDto(
                    p.Moneda.Trim(),
                    p.PresupuestoGestionado,
                    p.PresupuestoEjecutado,
                    p.PresupuestoComprometido,
                    p.PresupuestoDisponible,
                    IndicadorDireccionPresupuesto.CalcularPorcentajeEjecutado(p.PresupuestoEjecutado, p.PresupuestoGestionado)))
                .ToList();

            var ultimaActualizacion = filasPresupuesto.Count == 0
                ? indicador.UltimaActualizacionTiempoReal
                : new[] { indicador.UltimaActualizacionTiempoReal }
                    .Concat(filasPresupuesto.Select(p => p.UltimaActualizacionTiempoReal))
                    .Max();

            return new IndicadorDireccionItemDto(
                indicador.Id,
                indicador.ProgramaBecaId,
                indicador.PeriodoAcademicoId,
                indicador.PostulantesRecibidos,
                indicador.PostulantesActivosCiclo,
                indicador.BecasActivadas,
                indicador.TasaAprobacionPorcentaje,
                indicador.BecariosEnRiesgoIncumplimiento,
                presupuestosDto,
                ultimaActualizacion);
        }).ToList();

        return PanelIndicadoresDireccionDto.Construir(items, filtrosAplicados);
    }
}
