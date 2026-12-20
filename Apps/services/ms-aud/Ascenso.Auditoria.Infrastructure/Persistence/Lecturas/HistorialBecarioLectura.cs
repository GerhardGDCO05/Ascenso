using Ascenso.Auditoria.Application.Comun;
using Ascenso.Auditoria.Application.Historial.Consultas;
using Ascenso.Auditoria.Application.Historial.Puertos;
using Ascenso.Auditoria.Domain.Historial.Agregados;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Auditoria.Infrastructure.Persistence.Lecturas;

/// <summary>
/// Consultas de solo lectura sobre <c>audit.evento_historial_becario</c>.
/// </summary>
public sealed class HistorialBecarioLectura : IHistorialBecarioLectura
{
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
