using Ascenso.Postulaciones.Domain.Borradores.Agregados;
using Ascenso.Postulaciones.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Postulaciones.Infrastructure.Persistence.Repositorios;

/// <summary>
/// Implementación EF Core del repositorio de borradores de postulación.
/// </summary>
public sealed class BorradorPostulacionRepository : IBorradorPostulacionRepository
{
    private readonly PostulacionesDbContext _contexto;

    public BorradorPostulacionRepository(PostulacionesDbContext contexto)
    {
        _contexto = contexto ?? throw new ArgumentNullException(nameof(contexto));
    }

    public Task<BorradorPostulacion?> ObtenerPorIdAsync(
        Guid borradorId,
        CancellationToken cancellationToken = default)
    {
        if (borradorId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del borrador es obligatorio.", nameof(borradorId));
        }

        return _contexto.BorradoresPostulacion
            .AsNoTracking()
            .Include(b => b.Documentos)
            .SingleOrDefaultAsync(b => b.Id == borradorId, cancellationToken);
    }

    public Task<BorradorPostulacion?> ObtenerParaActualizarPorIdAsync(
        Guid borradorId,
        CancellationToken cancellationToken = default)
    {
        if (borradorId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del borrador es obligatorio.", nameof(borradorId));
        }

        return _contexto.BorradoresPostulacion
            .Include(b => b.Documentos)
            .SingleOrDefaultAsync(b => b.Id == borradorId, cancellationToken);
    }

    public Task<BorradorPostulacion?> ObtenerPorPostulanteYConvocatoriaAsync(
        Guid postulanteId,
        Guid convocatoriaId,
        CancellationToken cancellationToken = default)
    {
        if (postulanteId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del postulante es obligatorio.", nameof(postulanteId));
        }

        if (convocatoriaId == Guid.Empty)
        {
            throw new ArgumentException("El identificador de la convocatoria es obligatorio.", nameof(convocatoriaId));
        }

        return _contexto.BorradoresPostulacion
            .AsNoTracking()
            .Include(b => b.Documentos)
            .SingleOrDefaultAsync(
                b => b.PostulanteId == postulanteId && b.ConvocatoriaId == convocatoriaId,
                cancellationToken);
    }

    public async Task<IReadOnlyList<BorradorPostulacion>> ListarPorPostulanteAsync(
        Guid postulanteId,
        CancellationToken cancellationToken = default)
    {
        if (postulanteId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del postulante es obligatorio.", nameof(postulanteId));
        }

        return await _contexto.BorradoresPostulacion
            .AsNoTracking()
            .Where(b => b.PostulanteId == postulanteId)
            .OrderByDescending(b => b.FechaUltimaModificacion)
            .ToListAsync(cancellationToken);
    }

    public async Task AgregarAsync(
        BorradorPostulacion borrador,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(borrador);
        await _contexto.BorradoresPostulacion.AddAsync(borrador, cancellationToken);
    }
}
