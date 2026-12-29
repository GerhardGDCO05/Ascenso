using Ascenso.Programas.Application.Programas.Abstracciones;
using Ascenso.Programas.Domain.Enums;
using Ascenso.Programas.Domain.Programas.Agregados;
using Ascenso.Programas.Domain.Universidades.Entidades;
using Ascenso.Programas.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Programas.Infrastructure.Adapters.Consultas;

/// <summary>
/// Lector EF Core optimizado (<c>AsNoTracking</c>) para los contratos internos de programas.
/// </summary>
public sealed class ProgramaInternoReader : IProgramaInternoReader
{
    private readonly ProgramasDbContext _contexto;

    public ProgramaInternoReader(ProgramasDbContext contexto)
    {
        _contexto = contexto ?? throw new ArgumentNullException(nameof(contexto));
    }

    public Task<ProgramaBeca?> ObtenerProgramaPorIdAsync(
        Guid programaBecaId,
        CancellationToken cancellationToken = default)
        => _contexto.ProgramasBeca
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == programaBecaId, cancellationToken);

    public async Task<DatosCondicionesProgramaInterno?> ObtenerDatosCondicionesAsync(
        Guid programaBecaId,
        Guid carreraId,
        Guid periodoAcademicoId,
        CancellationToken cancellationToken = default)
    {
        var programa = await _contexto.ProgramasBeca
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == programaBecaId, cancellationToken);

        if (programa is null)
        {
            return null;
        }

        var carrera = await _contexto.CarrerasElegibles
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == carreraId, cancellationToken);

        if (carrera is null)
        {
            return new DatosCondicionesProgramaInterno(programa, null, null, null);
        }

        var universidad = await _contexto.UniversidadesAliadas
            .AsNoTracking()
            .Include(item => item.Convenios)
            .SingleOrDefaultAsync(item => item.Id == carrera.UniversidadAliadaId, cancellationToken);

        var periodoTexto = periodoAcademicoId.ToString("D");

        var costoVigente = await _contexto.CostosMatriculaReferencia
            .AsNoTracking()
            .Where(costo => costo.CarreraElegibleId == carreraId
                && costo.Estado == EstadoVersionCosto.Vigente
                && EF.Functions.ILike(costo.PeriodoAcademicoId, periodoTexto))
            .OrderByDescending(costo => costo.NumeroVersion)
            .FirstOrDefaultAsync(cancellationToken);

        return new DatosCondicionesProgramaInterno(programa, universidad, carrera, costoVigente);
    }

    public async Task<DatosDisponibilidadProgramaInterna?> ObtenerDatosDisponibilidadAsync(
        Guid programaBecaId,
        CancellationToken cancellationToken = default)
    {
        var programa = await _contexto.ProgramasBeca
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == programaBecaId, cancellationToken);

        if (programa is null)
        {
            return null;
        }

        var comprometidoRenovaciones = await _contexto.ReservasPresupuestarias
            .AsNoTracking()
            .Where(reserva => reserva.ProgramaBecaId == programaBecaId
                && reserva.TipoReserva == TipoReservaPresupuestaria.Renovacion
                && (reserva.Estado == EstadoReservaPresupuestaria.Reservada
                    || reserva.Estado == EstadoReservaPresupuestaria.Confirmada))
            .SumAsync(reserva => (decimal?)reserva.Monto, cancellationToken) ?? 0.00m;

        return new DatosDisponibilidadProgramaInterna(programa, comprometidoRenovaciones);
    }

    public async Task<DatosCalendarioAcademicoInterno?> ObtenerDatosCalendarioAcademicoAsync(
        Guid programaBecaId,
        Guid periodoAcademicoId,
        CancellationToken cancellationToken = default)
    {
        var programa = await _contexto.ProgramasBeca
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == programaBecaId, cancellationToken);

        if (programa is null)
        {
            return null;
        }

        var calendario = await _contexto.CalendariosAcademicosPrograma
            .AsNoTracking()
            .SingleOrDefaultAsync(
                item => item.ProgramaBecaId == programaBecaId
                    && item.PeriodoAcademicoId == periodoAcademicoId,
                cancellationToken);

        return new DatosCalendarioAcademicoInterno(programa, calendario);
    }

    public async Task<DatosPlanDesembolsosInterno?> ObtenerDatosPlanDesembolsosAsync(
        Guid programaBecaId,
        Guid periodoAcademicoId,
        CancellationToken cancellationToken = default)
    {
        var programa = await _contexto.ProgramasBeca
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == programaBecaId, cancellationToken);

        if (programa is null)
        {
            return null;
        }

        var plan = await _contexto.PlanesDesembolsoPrograma
            .AsNoTracking()
            .Include(item => item.Cuotas)
            .SingleOrDefaultAsync(
                item => item.ProgramaBecaId == programaBecaId
                    && item.PeriodoAcademicoId == periodoAcademicoId,
                cancellationToken);

        return new DatosPlanDesembolsosInterno(programa, plan);
    }

    public async Task<DatosPeriodoSiguienteRenovacionInterno?> ObtenerDatosPeriodoSiguienteRenovacionAsync(
        Guid programaBecaId,
        Guid periodoOrigenId,
        CancellationToken cancellationToken = default)
    {
        var programa = await _contexto.ProgramasBeca
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == programaBecaId, cancellationToken);

        if (programa is null)
        {
            return null;
        }

        var calendarioOrigen = await _contexto.CalendariosAcademicosPrograma
            .AsNoTracking()
            .SingleOrDefaultAsync(
                item => item.ProgramaBecaId == programaBecaId
                    && item.PeriodoAcademicoId == periodoOrigenId,
                cancellationToken);

        if (calendarioOrigen is null || !calendarioOrigen.PeriodoSiguienteId.HasValue)
        {
            return new DatosPeriodoSiguienteRenovacionInterno(programa, calendarioOrigen, null);
        }

        var periodoSiguienteId = calendarioOrigen.PeriodoSiguienteId.Value;

        var calendarioSiguiente = await _contexto.CalendariosAcademicosPrograma
            .AsNoTracking()
            .SingleOrDefaultAsync(
                item => item.ProgramaBecaId == programaBecaId
                    && item.PeriodoAcademicoId == periodoSiguienteId,
                cancellationToken);

        return new DatosPeriodoSiguienteRenovacionInterno(programa, calendarioOrigen, calendarioSiguiente);
    }

    public async Task<DatosPlanRenovacionInterno?> ObtenerDatosPlanRenovacionAsync(
        Guid programaBecaId,
        Guid periodoSolicitadoId,
        CancellationToken cancellationToken = default)
    {
        var programa = await _contexto.ProgramasBeca
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == programaBecaId, cancellationToken);

        if (programa is null)
        {
            return null;
        }

        var plan = await _contexto.PlanesDesembolsoPrograma
            .AsNoTracking()
            .Include(item => item.Cuotas)
            .SingleOrDefaultAsync(
                item => item.ProgramaBecaId == programaBecaId
                    && item.PeriodoAcademicoId == periodoSolicitadoId,
                cancellationToken);

        if (plan is null)
        {
            return new DatosPlanRenovacionInterno(programa, null, null);
        }

        var periodoTexto = periodoSolicitadoId.ToString("D");
        CostoMatriculaReferencia? costoVigente = null;

        if (plan.CostoMatriculaReferenciaId.HasValue)
        {
            costoVigente = await _contexto.CostosMatriculaReferencia
                .AsNoTracking()
                .SingleOrDefaultAsync(
                    costo => costo.Id == plan.CostoMatriculaReferenciaId.Value
                        && costo.Estado == EstadoVersionCosto.Vigente
                        && EF.Functions.ILike(costo.PeriodoAcademicoId, periodoTexto),
                    cancellationToken);
        }
        else if (programa.CriteriosElegibilidad is not null
            && programa.CriteriosElegibilidad.CarrerasElegiblesIds.Count > 0)
        {
            var carrerasIds = programa.CriteriosElegibilidad.CarrerasElegiblesIds;
            costoVigente = await _contexto.CostosMatriculaReferencia
                .AsNoTracking()
                .Where(costo => carrerasIds.Contains(costo.CarreraElegibleId)
                    && costo.Estado == EstadoVersionCosto.Vigente
                    && EF.Functions.ILike(costo.PeriodoAcademicoId, periodoTexto))
                .OrderByDescending(costo => costo.NumeroVersion)
                .FirstOrDefaultAsync(cancellationToken);
        }

        return new DatosPlanRenovacionInterno(programa, plan, costoVigente);
    }

    public async Task<DatosVinculoProgramaUniversidadInterno?> ObtenerDatosVinculoUniversidadAsync(
        Guid programaBecaId,
        Guid universidadAliadaId,
        CancellationToken cancellationToken = default)
    {
        var programa = await _contexto.ProgramasBeca
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == programaBecaId, cancellationToken);

        if (programa is null)
        {
            return null;
        }

        var universidad = await _contexto.UniversidadesAliadas
            .AsNoTracking()
            .Include(item => item.Convenios)
            .SingleOrDefaultAsync(item => item.Id == universidadAliadaId, cancellationToken);

        return new DatosVinculoProgramaUniversidadInterno(programa, universidad);
    }

    public Task<bool> ExisteMovimientoEnProgramaAsync(
        Guid programaBecaId,
        Guid movimientoId,
        CancellationToken cancellationToken = default)
        => _contexto.MovimientosPresupuestarios
            .AsNoTracking()
            .AnyAsync(
                movimiento => movimiento.Id == movimientoId
                    && movimiento.ProgramaBecaId == programaBecaId,
                cancellationToken);

    public Task<bool> PeriodoEnUsoAsync(Guid periodoId, string codigo, CancellationToken ct)
    {
        // Algunos registros históricos de Programas conservan el código académico en vez del UUID.
        var id = periodoId.ToString("D");
        var compacto = periodoId.ToString("N");
        var codigoLiteral = codigo.Trim().Replace("!", "!!", StringComparison.Ordinal)
            .Replace("%", "!%", StringComparison.Ordinal).Replace("_", "!_", StringComparison.Ordinal);
        var referenciasTexto = _contexto.ProgramasBeca.Select(p => new { p.Id, Periodo = p.PeriodoInicialId })
            .Concat(_contexto.AportesDonante.Select(p => new { p.Id, Periodo = p.PeriodoAcademicoId }))
            .Concat(_contexto.AsignacionesFondoPrograma.Select(p => new { p.Id, Periodo = p.PeriodoAcademicoId }))
            .Concat(_contexto.CostosMatriculaReferencia.Select(p => new { p.Id, Periodo = p.PeriodoAcademicoId }))
            .Concat(_contexto.Convocatorias.Select(p => new { p.Id, Periodo = p.PeriodoAcademicoId }))
            .Concat(_contexto.ReservasPresupuestarias.Select(p => new { p.Id, Periodo = p.PeriodoAcademicoId }))
            .Concat(_contexto.MovimientosPresupuestarios.Select(p => new { p.Id, Periodo = p.PeriodoAcademicoId }))
            .Where(r => EF.Functions.ILike(r.Periodo, id) || EF.Functions.ILike(r.Periodo, compacto)
                || EF.Functions.ILike(r.Periodo, codigoLiteral, "!"));

        return _contexto.CalendariosAcademicosPrograma
            .Where(c => c.PeriodoAcademicoId == periodoId || c.PeriodoSiguienteId == periodoId)
            .Select(c => c.Id)
            .Concat(_contexto.PlanesDesembolsoPrograma.Where(p => p.PeriodoAcademicoId == periodoId).Select(p => p.Id))
            .Concat(referenciasTexto.Select(r => r.Id))
            .AnyAsync(ct);
    }
}
