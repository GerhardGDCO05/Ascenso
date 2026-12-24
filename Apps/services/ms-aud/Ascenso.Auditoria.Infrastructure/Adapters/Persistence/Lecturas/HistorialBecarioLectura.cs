using Ascenso.Auditoria.Application.Comun;
using Ascenso.Auditoria.Application.Historial.Consultas;
using Ascenso.Auditoria.Application.Historial.Puertos;
using Ascenso.Auditoria.Domain.Historial.Agregados;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Lecturas;

/// <summary>
/// Consultas de solo lectura sobre <c>audit.evento_historial_becario</c>.
/// </summary>
public sealed class HistorialBecarioLectura : IHistorialBecarioLectura
{
    /// <summary>Código de MS-BEC para los hechos que cambian el estado de una beca.</summary>
    public const string TipoEntidadBeca = "BECA";

    private readonly AuditoriaDbContext _dbContext;

    public HistorialBecarioLectura(AuditoriaDbContext dbContext)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    }

    public async Task<PaginaResultado<HechoHistorialDto>> ObtenerPorPostulanteAsync(
        Guid postulanteEstudianteId,
        Guid? periodoAcademicoId,
        int pagina,
        int tamanoPagina,
        CancellationToken cancellationToken = default)
    {
        var consulta = _dbContext.EventosHistorialBecario
            .AsNoTracking()
            .Where(e => e.PostulanteEstudianteId == postulanteEstudianteId);

        if (periodoAcademicoId is { } periodoId)
        {
            consulta = consulta.Where(e => e.PeriodoAcademicoId == periodoId);
        }

        var total = await consulta.LongCountAsync(cancellationToken);
        var eventos = await consulta
            .OrderByDescending(e => e.FechaHecho)
            .ThenByDescending(e => e.Id)
            .Skip((pagina - 1) * tamanoPagina)
            .Take(tamanoPagina)
            .ToListAsync(cancellationToken);

        return new PaginaResultado<HechoHistorialDto>(
            eventos.Select(ADto).ToList(),
            pagina,
            tamanoPagina,
            total);
    }

    public async Task<IReadOnlyList<EstadoBecaDto>> ObtenerEstadosBecasAsync(
        Guid postulanteEstudianteId,
        CancellationToken cancellationToken = default)
    {
        var hechosBeca = await _dbContext.EventosHistorialBecario
            .AsNoTracking()
            .Where(e => e.PostulanteEstudianteId == postulanteEstudianteId && e.TipoEntidad == TipoEntidadBeca)
            .ToListAsync(cancellationToken);

        return hechosBeca
            .GroupBy(e => e.BecaId)
            .Select(beca => beca.OrderByDescending(e => e.FechaHecho).ThenByDescending(e => e.Id).First())
            .OrderByDescending(e => e.FechaHecho)
            .Select(AEstadoBeca)
            .ToList();
    }

    public async Task<PaginaResultado<EstadoBecaDto>> BuscarBecasAsync(
        Guid? programaBecaId,
        Guid? periodoAcademicoId,
        int pagina,
        int tamanoPagina,
        CancellationToken cancellationToken = default)
    {
        var hechosBeca = _dbContext.EventosHistorialBecario
            .AsNoTracking()
            .Where(e => e.TipoEntidad == TipoEntidadBeca);

        if (programaBecaId is { } programaId)
        {
            hechosBeca = hechosBeca.Where(e => e.ProgramaBecaId == programaId);
        }

        if (periodoAcademicoId is { } periodoId)
        {
            hechosBeca = hechosBeca.Where(e => e.PeriodoAcademicoId == periodoId);
        }

        // Último hecho de cada beca: el que no tiene otro posterior de la misma beca.
        var ultimos = hechosBeca.Where(e => e.Id == _dbContext.EventosHistorialBecario
            .Where(o => o.BecaId == e.BecaId && o.TipoEntidad == TipoEntidadBeca)
            .OrderByDescending(o => o.FechaHecho)
            .ThenByDescending(o => o.Id)
            .Select(o => o.Id)
            .First());

        var total = await ultimos.LongCountAsync(cancellationToken);
        var becas = await ultimos
            .OrderBy(e => e.PostulanteEstudianteId)
            .ThenBy(e => e.BecaId)
            .Skip((pagina - 1) * tamanoPagina)
            .Take(tamanoPagina)
            .ToListAsync(cancellationToken);

        return new PaginaResultado<EstadoBecaDto>(becas.Select(AEstadoBeca).ToList(), pagina, tamanoPagina, total);
    }

    private static EstadoBecaDto AEstadoBeca(EventoHistorialBecario e)
        => new(
            e.PostulanteEstudianteId,
            e.BecaId,
            e.CadenaBecaId,
            e.ProgramaBecaId,
            e.PeriodoAcademicoId,
            e.EstadoNuevo,
            e.FechaHecho);

    internal static HechoHistorialDto ADto(EventoHistorialBecario e)
        => new(
            e.FechaHecho,
            e.TipoEntidad,
            e.EntidadReferenciaId,
            e.BecaId,
            e.CadenaBecaId,
            e.ProgramaBecaId,
            e.PeriodoAcademicoId,
            e.EstadoAnterior,
            e.EstadoNuevo,
            e.MotivoJustificado,
            e.EstadoTerminalIrreversible,
            e.UsuarioAutorId,
            e.AutorizacionOtpId is not null);
}
