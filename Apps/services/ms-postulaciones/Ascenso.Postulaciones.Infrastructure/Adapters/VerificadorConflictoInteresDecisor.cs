using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Postulaciones.Infrastructure.Adapters;

/// <summary>
/// Adaptador EF Core real para verificar si un usuario decisor tiene un <c>ConflictoInteres</c>
/// declarado sobre alguna de las postulaciones consultadas de la convocatoria (RN-POS-06).
/// </summary>
public sealed class VerificadorConflictoInteresDecisor : IVerificadorConflictoInteresDecisor
{
    private readonly PostulacionesDbContext _contexto;

    public VerificadorConflictoInteresDecisor(PostulacionesDbContext contexto)
    {
        _contexto = contexto ?? throw new ArgumentNullException(nameof(contexto));
    }

    public Task<bool> TieneConflictoEnPostulacionesAsync(
        Guid convocatoriaId,
        Guid usuarioDecisorId,
        IReadOnlyCollection<Guid> postulacionIds,
        CancellationToken cancellationToken = default)
    {
        if (convocatoriaId == Guid.Empty)
        {
            throw new ArgumentException(
                "El identificador de la convocatoria es obligatorio.",
                nameof(convocatoriaId));
        }

        if (usuarioDecisorId == Guid.Empty)
        {
            throw new ArgumentException(
                "El identificador del usuario decisor es obligatorio.",
                nameof(usuarioDecisorId));
        }

        ArgumentNullException.ThrowIfNull(postulacionIds);

        if (postulacionIds.Count == 0 || postulacionIds.Any(id => id == Guid.Empty))
        {
            throw new ArgumentException(
                "La colección de postulaciones a verificar no puede estar vacía ni contener identificadores vacíos.",
                nameof(postulacionIds));
        }

        return _contexto.ConflictosInteres
            .AsNoTracking()
            .AnyAsync(
                conflicto => conflicto.UsuarioDeclaranteId == usuarioDecisorId
                    && conflicto.ConvocatoriaId == convocatoriaId
                    && postulacionIds.Contains(conflicto.PostulacionId),
                cancellationToken);
    }
}
