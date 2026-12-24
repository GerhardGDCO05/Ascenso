using Ascenso.Programas.Application.Programas.Abstracciones;
using Ascenso.Programas.Domain.Enums;
using Ascenso.Programas.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Programas.Infrastructure.Consultas;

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
}
