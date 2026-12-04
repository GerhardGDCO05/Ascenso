using Ascenso.Postulaciones.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Postulaciones.Infrastructure.Persistence.Repositorios;

/// <summary>
/// Implementación EF Core del puerto de lectura que deriva la convocatoria de una postulación
/// desde las asignaciones de evaluación o, en su defecto, desde los resultados consolidados locales.
/// </summary>
public sealed class ConsultaContextoConflictoInteresRepository : IConsultaContextoConflictoInteresRepository
{
    private readonly PostulacionesDbContext _contexto;

    public ConsultaContextoConflictoInteresRepository(PostulacionesDbContext contexto)
    {
        _contexto = contexto ?? throw new ArgumentNullException(nameof(contexto));
    }

    public async Task<Guid?> ObtenerConvocatoriaIdPorPostulacionAsync(
        Guid postulacionId,
        CancellationToken cancellationToken = default)
    {
        if (postulacionId == Guid.Empty)
        {
            throw new ArgumentException(
                "El identificador de la postulación es obligatorio.",
                nameof(postulacionId));
        }

        var convocatoriaDesdeAsignacion = await _contexto.AsignacionesEvaluacion
            .AsNoTracking()
            .Where(asignacion => asignacion.PostulacionId == postulacionId)
            .Select(asignacion => (Guid?)asignacion.ConvocatoriaId)
            .FirstOrDefaultAsync(cancellationToken);

        if (convocatoriaDesdeAsignacion.HasValue)
        {
            return convocatoriaDesdeAsignacion;
        }

        return await _contexto.ResultadosConsolidadosRanking
            .AsNoTracking()
            .Where(resultado => resultado.PostulacionId == postulacionId)
            .Select(resultado => (Guid?)resultado.ConvocatoriaId)
            .FirstOrDefaultAsync(cancellationToken);
    }
}
