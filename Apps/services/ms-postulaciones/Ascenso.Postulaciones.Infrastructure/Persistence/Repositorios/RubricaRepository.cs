using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Rubricas.Agregados;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Postulaciones.Infrastructure.Persistence.Repositorios;

/// <summary>
/// Implementación EF Core del repositorio de rúbricas de evaluación.
/// </summary>
public sealed class RubricaRepository : IRubricaRepository
{
    private readonly PostulacionesDbContext _contexto;

    public RubricaRepository(PostulacionesDbContext contexto)
    {
        _contexto = contexto ?? throw new ArgumentNullException(nameof(contexto));
    }

    public Task<RubricaEvaluacion?> ObtenerPorIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("El identificador de la rúbrica es obligatorio.", nameof(id));
        }

        return _contexto.Rubricas
            .AsNoTracking()
            .Include(rubrica => rubrica.Criterios)
            .Where(rubrica => rubrica.Id == id)
            .SingleOrDefaultAsync(cancellationToken);
    }

    public Task<RubricaEvaluacion?> ObtenerParaActualizarPorIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("El identificador de la rúbrica es obligatorio.", nameof(id));
        }

        return _contexto.Rubricas
            .Include(rubrica => rubrica.Criterios)
            .Where(rubrica => rubrica.Id == id)
            .SingleOrDefaultAsync(cancellationToken);
    }

    public Task<bool> ExistePorProgramaYConvocatoriaAsync(
        Guid programaBecaId,
        Guid convocatoriaId,
        CancellationToken cancellationToken = default)
    {
        if (programaBecaId == Guid.Empty)
        {
            throw new ArgumentException(
                "El identificador del programa de beca es obligatorio.",
                nameof(programaBecaId));
        }

        if (convocatoriaId == Guid.Empty)
        {
            throw new ArgumentException(
                "El identificador de la convocatoria es obligatorio.",
                nameof(convocatoriaId));
        }

        return _contexto.Rubricas
            .AsNoTracking()
            .AnyAsync(
                rubrica => rubrica.ProgramaBecaId == programaBecaId
                    && rubrica.ConvocatoriaId == convocatoriaId,
                cancellationToken);
    }

    public async Task AgregarAsync(
        RubricaEvaluacion rubrica,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(rubrica);
        await _contexto.Rubricas.AddAsync(rubrica, cancellationToken);
    }

    public async Task<bool> BloquearSiPublicadaAsync(
        Guid rubricaId,
        MotivoBloqueoRubrica motivo,
        DateTimeOffset fechaBloqueo,
        Guid usuarioModificacionId,
        CancellationToken cancellationToken = default)
    {
        if (rubricaId == Guid.Empty)
        {
            throw new ArgumentException("El identificador de la rúbrica es obligatorio.", nameof(rubricaId));
        }

        if (!Enum.IsDefined(motivo))
        {
            throw new ArgumentOutOfRangeException(
                nameof(motivo),
                motivo,
                "El motivo de bloqueo de la rúbrica no es válido.");
        }

        if (fechaBloqueo == default)
        {
            throw new ArgumentException("La fecha de bloqueo es obligatoria.", nameof(fechaBloqueo));
        }

        if (usuarioModificacionId == Guid.Empty)
        {
            throw new ArgumentException(
                "El usuario de modificación es obligatorio.",
                nameof(usuarioModificacionId));
        }

        var fechaBloqueoUtc = fechaBloqueo.ToUniversalTime();

        var filasAfectadas = await _contexto.Rubricas
            .Where(rubrica => rubrica.Id == rubricaId && rubrica.Estado == EstadoRubrica.Publicada)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(rubrica => rubrica.Estado, EstadoRubrica.Bloqueada)
                    .SetProperty(rubrica => rubrica.MotivoBloqueo, (MotivoBloqueoRubrica?)motivo)
                    .SetProperty(rubrica => rubrica.FechaBloqueo, (DateTimeOffset?)fechaBloqueoUtc)
                    .SetProperty(rubrica => rubrica.FechaUltimaModificacion, fechaBloqueoUtc)
                    .SetProperty(rubrica => rubrica.UsuarioModificacionId, usuarioModificacionId)
                    .SetProperty(rubrica => rubrica.Version, rubrica => rubrica.Version + 1),
                cancellationToken);

        return filasAfectadas > 0;
    }

    public void DescartarCambiosPendientes(RubricaEvaluacion rubrica)
    {
        ArgumentNullException.ThrowIfNull(rubrica);

        foreach (var criterio in rubrica.Criterios)
        {
            var entradaCriterio = _contexto.Entry(criterio);
            if (entradaCriterio.State != EntityState.Detached)
            {
                entradaCriterio.State = EntityState.Detached;
            }
        }

        var entradaRubrica = _contexto.Entry(rubrica);
        if (entradaRubrica.State != EntityState.Detached)
        {
            entradaRubrica.State = EntityState.Detached;
        }
    }
}
