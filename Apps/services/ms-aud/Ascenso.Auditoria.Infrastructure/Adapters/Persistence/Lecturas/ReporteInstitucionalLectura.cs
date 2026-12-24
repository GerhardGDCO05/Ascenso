using Ascenso.Auditoria.Application.Reportes.Consultas.ObtenerPanelInstitucional;
using Ascenso.Auditoria.Application.Reportes.Puertos;
using Ascenso.Auditoria.Domain.Reportes.Agregados;
using Ascenso.Auditoria.Domain.Reportes.Enums;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Lecturas;

/// <summary>
/// Calcula los indicadores del panel sobre la proyección de MS-AUD, sin tocar las
/// bases transaccionales de los demás microservicios.
/// </summary>
public sealed class ReporteInstitucionalLectura : IReporteInstitucionalLectura
{
    private readonly AuditoriaDbContext _dbContext;

    public ReporteInstitucionalLectura(AuditoriaDbContext dbContext)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    }

    public async Task<PanelInstitucionalDto> ObtenerPanelAsync(
        FiltroPanelInstitucional filtro,
        DateTimeOffset fechaCorte,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filtro);

        var hechos = Filtrar(_dbContext.HechosReporte.AsNoTracking(), filtro);

        var postulaciones = hechos.Where(h => h.TipoHecho == TipoHechoReporte.PostulacionRecibida && h.PostulanteEstudianteId != null);
        var becasFinalizadas = _dbContext.HechosReporte.AsNoTracking()
            .Where(h => h.TipoHecho == TipoHechoReporte.BecaFinalizada)
            .Select(h => h.BecaId);
        var becasActivas = hechos.Where(h =>
            h.TipoHecho == TipoHechoReporte.BecaActivada
            && h.BecaId != null
            && !becasFinalizadas.Contains(h.BecaId));

        var totalPostulantes = await postulaciones.Select(h => h.PostulanteEstudianteId).Distinct().LongCountAsync(cancellationToken);
        var becariosActivos = await becasActivas.Select(h => h.BecaId).Distinct().LongCountAsync(cancellationToken);

        var montos = await hechos
            .Where(h => h.TipoHecho == TipoHechoReporte.PresupuestoAsignado
                || h.TipoHecho == TipoHechoReporte.DesembolsoConfirmado
                || h.TipoHecho == TipoHechoReporte.DesembolsoRevertido)
            .GroupBy(h => new { h.Moneda, h.TipoHecho })
            .Select(g => new { g.Key.Moneda, g.Key.TipoHecho, Total = g.Sum(h => h.Monto) })
            .ToListAsync(cancellationToken);

        var balances = montos
            .GroupBy(m => m.Moneda!)
            .OrderBy(m => m.Key, StringComparer.Ordinal)
            .Select(moneda => new BalancePresupuestarioDto(
                moneda.Key,
                moneda.Where(m => m.TipoHecho == TipoHechoReporte.PresupuestoAsignado).Sum(m => m.Total),
                moneda.Where(m => m.TipoHecho == TipoHechoReporte.DesembolsoConfirmado).Sum(m => m.Total)
                    - moneda.Where(m => m.TipoHecho == TipoHechoReporte.DesembolsoRevertido).Sum(m => m.Total)))
            .ToList();

        var postulantesPorPrograma = await postulaciones
            .GroupBy(h => h.ProgramaBecaId)
            .Select(g => new { ProgramaBecaId = g.Key, Total = g.Select(h => h.PostulanteEstudianteId).Distinct().LongCount() })
            .ToListAsync(cancellationToken);
        var activosPorPrograma = await becasActivas
            .GroupBy(h => h.ProgramaBecaId)
            .Select(g => new { ProgramaBecaId = g.Key, Total = g.Select(h => h.BecaId).Distinct().LongCount() })
            .ToListAsync(cancellationToken);

        var porPrograma = postulantesPorPrograma.Select(p => p.ProgramaBecaId)
            .Union(activosPorPrograma.Select(a => a.ProgramaBecaId))
            .Order()
            .Select(programa => new MetricaProgramaDto(
                programa,
                postulantesPorPrograma.SingleOrDefault(p => p.ProgramaBecaId == programa)?.Total ?? 0,
                activosPorPrograma.SingleOrDefault(a => a.ProgramaBecaId == programa)?.Total ?? 0))
            .ToList();

        return new PanelInstitucionalDto(totalPostulantes, becariosActivos, balances, porPrograma, fechaCorte);
    }

    private static IQueryable<HechoReporteInstitucional> Filtrar(
        IQueryable<HechoReporteInstitucional> hechos,
        FiltroPanelInstitucional filtro)
    {
        if (filtro.PeriodoAcademicoId is { } periodo)
        {
            hechos = hechos.Where(h => h.PeriodoAcademicoId == periodo);
        }

        if (filtro.ProgramaBecaId is { } programa)
        {
            hechos = hechos.Where(h => h.ProgramaBecaId == programa);
        }

        if (filtro.UniversidadAliadaId is { } universidad)
        {
            // El presupuesto se asigna al programa y no lleva universidad ni carrera: se
            // conserva para que el balance no muestre desembolsos sin presupuesto.
            hechos = hechos.Where(h => h.UniversidadAliadaId == universidad || (h.TipoHecho == TipoHechoReporte.PresupuestoAsignado && h.UniversidadAliadaId == null && h.CarreraId == null));
        }

        if (filtro.CarreraId is { } carrera)
        {
            hechos = hechos.Where(h => h.CarreraId == carrera || (h.TipoHecho == TipoHechoReporte.PresupuestoAsignado && h.UniversidadAliadaId == null && h.CarreraId == null));
        }

        return hechos;
    }
}
