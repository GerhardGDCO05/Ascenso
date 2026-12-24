using Ascenso.Auditoria.Application.Historial.Puertos;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Lecturas;

/// <summary>
/// Toma las claves de la beca de su último hecho en <c>audit.evento_historial_becario</c>.
/// </summary>
public sealed class ContextoBecaHistorialLectura : IContextoBecaHistorial
{
    private readonly AuditoriaDbContext _dbContext;

    public ContextoBecaHistorialLectura(AuditoriaDbContext dbContext)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    }

    public Task<ContextoBecaHistorial?> ObtenerAsync(Guid becaId, CancellationToken cancellationToken = default)
        => _dbContext.EventosHistorialBecario
            .AsNoTracking()
            .Where(e => e.BecaId == becaId)
            .OrderByDescending(e => e.FechaHecho)
            .ThenByDescending(e => e.Id)
            .Select(e => new ContextoBecaHistorial(e.PostulanteEstudianteId, e.CadenaBecaId, e.ProgramaBecaId, e.PeriodoAcademicoId))
            .FirstOrDefaultAsync(cancellationToken);
}
