using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Postulaciones.Agregados;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Postulaciones.Infrastructure.Persistence.Repositorios;

/// <summary>
/// Repositorio EF Core para el agregado <see cref="Postulacion"/>.
/// </summary>
public sealed class PostulacionRepository : IPostulacionRepository
{
    private readonly PostulacionesDbContext _dbContext;

    public PostulacionRepository(PostulacionesDbContext dbContext)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    }

    public Task<Postulacion?> ObtenerPorIdAsync(
        Guid postulacionId,
        CancellationToken cancellationToken = default)
        => _dbContext.Postulaciones
            .AsNoTracking()
            .AsSplitQuery()
            .Include(p => p.Documentos)
            .ThenInclude(d => d.Historial)
            .Include(p => p.VerificacionesElegibilidad)
            .Include(p => p.HistorialEstados)
            .SingleOrDefaultAsync(p => p.Id == postulacionId, cancellationToken);

    public Task<Postulacion?> ObtenerParaActualizarPorIdAsync(
        Guid postulacionId,
        CancellationToken cancellationToken = default)
        => _dbContext.Postulaciones
            .AsSplitQuery()
            .Include(p => p.Documentos)
            .ThenInclude(d => d.Historial)
            .Include(p => p.VerificacionesElegibilidad)
            .Include(p => p.HistorialEstados)
            .SingleOrDefaultAsync(p => p.Id == postulacionId, cancellationToken);

    public Task<Postulacion?> ObtenerPorPostulanteYConvocatoriaAsync(
        Guid postulanteId,
        Guid convocatoriaId,
        CancellationToken cancellationToken = default)
        => _dbContext.Postulaciones
            .AsNoTracking()
            .AsSplitQuery()
            .Include(p => p.Documentos)
            .ThenInclude(d => d.Historial)
            .Include(p => p.VerificacionesElegibilidad)
            .Include(p => p.HistorialEstados)
            .SingleOrDefaultAsync(
                p => p.PostulanteId == postulanteId && p.ConvocatoriaId == convocatoriaId,
                cancellationToken);

    public async Task<IReadOnlyList<Postulacion>> ListarPorPostulanteAsync(
        Guid postulanteId,
        CancellationToken cancellationToken = default)
        => await _dbContext.Postulaciones
            .AsNoTracking()
            .AsSplitQuery()
            .Include(p => p.Documentos)
            .ThenInclude(d => d.Historial)
            .Include(p => p.VerificacionesElegibilidad)
            .Include(p => p.HistorialEstados)
            .Where(p => p.PostulanteId == postulanteId)
            .OrderByDescending(p => p.FechaEnvio)
            .ToArrayAsync(cancellationToken);

    public async Task<IReadOnlyList<Postulacion>> ListarConSubsanacionVencidaAsync(
        DateTimeOffset ahoraUtc,
        CancellationToken cancellationToken = default)
    {
        var instanteUtc = ahoraUtc.ToUniversalTime();

        return await _dbContext.Postulaciones
            .AsNoTracking()
            .AsSplitQuery()
            .Include(p => p.Documentos)
            .ThenInclude(d => d.Historial)
            .Where(p => p.Estado == EstadoPostulacion.EnVerificacion
                && p.Documentos.Any(d =>
                    (d.Estado == EstadoDocumentoPostulacion.Rechazado
                        || (d.Estado == EstadoDocumentoPostulacion.NoSubsanado && !d.Congelado))
                    && d.FechaLimiteCorreccion != null
                    && d.FechaLimiteCorreccion < instanteUtc))
            .OrderBy(p => p.FechaEnvio)
            .ToArrayAsync(cancellationToken);
    }

    public Task AgregarAsync(
        Postulacion postulacion,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(postulacion);
        return _dbContext.Postulaciones.AddAsync(postulacion, cancellationToken).AsTask();
    }
}
