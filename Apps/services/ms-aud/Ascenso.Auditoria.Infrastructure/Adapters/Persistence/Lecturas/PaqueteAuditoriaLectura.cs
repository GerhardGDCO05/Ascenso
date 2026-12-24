using Ascenso.Auditoria.Application.AuditoriaExterna.Puertos;
using Ascenso.Auditoria.Domain.AuditoriaExterna.Agregados;
using Ascenso.Auditoria.Domain.AuditoriaExterna.ObjetosValor;
using Ascenso.Auditoria.Domain.Reportes.Enums;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Lecturas;

/// <summary>
/// Lee de <c>audit.hecho_reporte_institucional</c> los movimientos de fondos y las becas
/// del alcance de una plantilla (HU-36B). Reglas de filtrado:
/// periodos obligatorios; programas opcionales; con donantes, solo los programas que esos
/// donantes financian y solo sus aportes; con universidades, los hechos de beca deben ser
/// de esas universidades y los hechos de nivel programa (sin universidad) se conservan.
/// Solo entran hechos recibidos hasta la fecha de corte.
/// </summary>
public sealed class PaqueteAuditoriaLectura : IPaqueteAuditoriaLectura
{
    private static readonly TipoHechoReporte[] _monetarios =
    [
        TipoHechoReporte.PresupuestoAsignado,
        TipoHechoReporte.FondoDonanteAsignado,
        TipoHechoReporte.DesembolsoConfirmado,
        TipoHechoReporte.DesembolsoRevertido,
    ];

    private readonly AuditoriaDbContext _dbContext;

    public PaqueteAuditoriaLectura(AuditoriaDbContext dbContext)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    }

    public async Task<DatosPaqueteAuditoria> ObtenerDatosAsync(
        PlantillaExportacionAuditoria plantilla,
        DateTimeOffset fechaCorte,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(plantilla);

        var periodos = plantilla.PeriodosAcademicosIds;
        var hechos = _dbContext.HechosReporte.AsNoTracking()
            .Where(h => periodos.Contains(h.PeriodoAcademicoId) && h.FechaCreacion <= fechaCorte);

        if (plantilla.ProgramasIds.Length > 0)
        {
            var programas = plantilla.ProgramasIds;
            hechos = hechos.Where(h => programas.Contains(h.ProgramaBecaId));
        }

        if (plantilla.DonantesIds.Length > 0)
        {
            var donantes = plantilla.DonantesIds;
            var financiados = hechos
                .Where(h => h.TipoHecho == TipoHechoReporte.FondoDonanteAsignado && h.DonanteId != null && donantes.Contains(h.DonanteId.Value))
                .Select(h => h.ProgramaBecaId);
            hechos = hechos.Where(h => financiados.Contains(h.ProgramaBecaId)
                && (h.TipoHecho != TipoHechoReporte.FondoDonanteAsignado || donantes.Contains(h.DonanteId!.Value)));
        }

        if (plantilla.UniversidadesIds.Length > 0)
        {
            var universidades = plantilla.UniversidadesIds;
            hechos = hechos.Where(h => h.UniversidadAliadaId == null || universidades.Contains(h.UniversidadAliadaId.Value));
        }

        var movimientos = await hechos
            .Where(h => _monetarios.Contains(h.TipoHecho) && h.Moneda != null)
            .OrderBy(h => h.FechaHecho)
            .ThenBy(h => h.EventoOrigenId)
            .Select(h => new MovimientoFondo(
                h.EventoOrigenId,
                h.MicroservicioOrigen,
                h.TipoHecho,
                h.FechaHecho,
                h.FechaCreacion,
                h.ProgramaBecaId,
                h.PeriodoAcademicoId,
                h.UniversidadAliadaId,
                h.CarreraId,
                h.BecaId,
                h.DonanteId,
                h.Monto,
                h.Moneda!))
            .ToListAsync(cancellationToken);

        var activaciones = await hechos
            .Where(h => h.TipoHecho == TipoHechoReporte.BecaActivada && h.BecaId != null)
            .Select(h => new { BecaId = h.BecaId!.Value, h.PostulanteEstudianteId, h.ProgramaBecaId, h.PeriodoAcademicoId, h.UniversidadAliadaId, h.CarreraId, h.FechaHecho })
            .ToListAsync(cancellationToken);
        // La finalización puede ocurrir en un periodo fuera del alcance de la plantilla, por
        // eso se busca sin los filtros, limitada a las becas activadas en el alcance.
        var becaIds = activaciones.Select(a => a.BecaId).Distinct().ToList();
        var finalizadas = (await _dbContext.HechosReporte.AsNoTracking()
            .Where(h => h.TipoHecho == TipoHechoReporte.BecaFinalizada && h.BecaId != null && becaIds.Contains(h.BecaId.Value))
            .Select(h => h.BecaId!.Value)
            .ToListAsync(cancellationToken)).ToHashSet();

        var becas = activaciones
            .GroupBy(a => a.BecaId)
            .Select(g => g.OrderBy(a => a.FechaHecho).First())
            .OrderBy(a => a.FechaHecho)
            .ThenBy(a => a.BecaId)
            .Select(a => new BecaNomina(a.BecaId, a.PostulanteEstudianteId, a.ProgramaBecaId, a.PeriodoAcademicoId, a.UniversidadAliadaId, a.CarreraId, a.FechaHecho, finalizadas.Contains(a.BecaId)))
            .ToList();

        return new DatosPaqueteAuditoria(movimientos, becas);
    }
}
