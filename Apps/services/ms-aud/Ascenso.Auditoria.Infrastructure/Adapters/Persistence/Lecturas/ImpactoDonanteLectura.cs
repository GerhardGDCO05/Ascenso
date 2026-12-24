using Ascenso.Auditoria.Application.Reportes.Puertos;
using Ascenso.Auditoria.Domain.Reportes.Enums;
using Ascenso.Auditoria.Domain.Reportes.ObjetosValor;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Lecturas;

/// <summary>
/// Obtiene de la proyección de reportería los programas que financia un donante,
/// sus aportes, los desembolsos de esos programas y las becas con su rango de ingreso
/// y su último promedio (RF-33).
/// </summary>
public sealed class ImpactoDonanteLectura : IImpactoDonanteLectura
{
    private readonly AuditoriaDbContext _dbContext;

    public ImpactoDonanteLectura(AuditoriaDbContext dbContext)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    }

    public async Task<DatosImpactoDonante> ObtenerDatosAsync(
        Guid donanteId,
        Guid? periodoAcademicoId,
        Guid? programaBecaId,
        CancellationToken cancellationToken = default)
    {
        var hechos = _dbContext.HechosReporte.AsNoTracking();
        if (periodoAcademicoId is { } periodo)
        {
            hechos = hechos.Where(h => h.PeriodoAcademicoId == periodo);
        }

        if (programaBecaId is { } programa)
        {
            hechos = hechos.Where(h => h.ProgramaBecaId == programa);
        }

        var fondos = hechos.Where(h => h.TipoHecho == TipoHechoReporte.FondoDonanteAsignado && h.DonanteId == donanteId);
        var aportes = await SumarPorMonedaAsync(fondos, cancellationToken);
        var programas = await fondos.Select(h => h.ProgramaBecaId).Distinct().ToListAsync(cancellationToken);

        if (programas.Count == 0)
        {
            return new DatosImpactoDonante(donanteId, [], aportes, [], []);
        }

        var enProgramas = hechos.Where(h => programas.Contains(h.ProgramaBecaId));
        var confirmados = await SumarPorMonedaAsync(enProgramas.Where(h => h.TipoHecho == TipoHechoReporte.DesembolsoConfirmado), cancellationToken);
        var revertidos = await SumarPorMonedaAsync(enProgramas.Where(h => h.TipoHecho == TipoHechoReporte.DesembolsoRevertido), cancellationToken);
        var desembolsos = confirmados
            .Select(c => new MontoPorMoneda(c.Moneda, c.Monto - revertidos.Where(r => r.Moneda == c.Moneda).Sum(r => r.Monto)))
            .ToList();

        var activaciones = await enProgramas
            .Where(h => h.TipoHecho == TipoHechoReporte.BecaActivada && h.BecaId != null)
            .Select(h => new { BecaId = h.BecaId!.Value, h.ProgramaBecaId, h.UniversidadAliadaId, h.CarreraId, h.RangoIngresoFamiliar, h.FechaHecho })
            .ToListAsync(cancellationToken);
        var becaIds = activaciones.Select(a => a.BecaId).Distinct().ToList();

        var finalizadas = (await _dbContext.HechosReporte.AsNoTracking()
            .Where(h => h.TipoHecho == TipoHechoReporte.BecaFinalizada && h.BecaId != null && becaIds.Contains(h.BecaId.Value))
            .Select(h => h.BecaId!.Value)
            .ToListAsync(cancellationToken)).ToHashSet();

        var resultados = await _dbContext.HechosReporte.AsNoTracking()
            .Where(h => h.TipoHecho == TipoHechoReporte.ResultadoAcademicoRegistrado && h.BecaId != null && becaIds.Contains(h.BecaId.Value))
            .Select(h => new { BecaId = h.BecaId!.Value, h.FechaHecho, h.PromedioAcademico })
            .ToListAsync(cancellationToken);
        var ultimoPromedio = resultados
            .GroupBy(r => r.BecaId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(r => r.FechaHecho).First().PromedioAcademico);

        var becas = activaciones
            .GroupBy(a => a.BecaId)
            .Select(g => g.OrderByDescending(a => a.FechaHecho).First())
            .Select(a => new BecaFinanciada(
                a.BecaId,
                a.ProgramaBecaId,
                a.UniversidadAliadaId,
                a.CarreraId,
                a.RangoIngresoFamiliar,
                ultimoPromedio.GetValueOrDefault(a.BecaId),
                !finalizadas.Contains(a.BecaId)))
            .ToList();

        return new DatosImpactoDonante(donanteId, programas, aportes, desembolsos, becas);
    }

    private static async Task<IReadOnlyList<MontoPorMoneda>> SumarPorMonedaAsync(
        IQueryable<Domain.Reportes.Agregados.HechoReporteInstitucional> hechos,
        CancellationToken cancellationToken)
        => (await hechos
            .Where(h => h.Moneda != null)
            .GroupBy(h => h.Moneda!)
            .Select(g => new { Moneda = g.Key, Total = g.Sum(h => h.Monto) })
            .ToListAsync(cancellationToken))
            .OrderBy(m => m.Moneda, StringComparer.Ordinal)
            .Select(m => new MontoPorMoneda(m.Moneda, m.Total))
            .ToList();
}
