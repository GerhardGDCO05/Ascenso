using Ascenso.Postulaciones.Domain.ConflictosInteres.Agregados;
using Ascenso.Postulaciones.Domain.Enums;

namespace Ascenso.Postulaciones.Application.ConflictosInteres.DTOs;

public static class ConflictoInteresMapeador
{
    public static ConflictoInteresDto ADto(this ConflictoInteres conflicto)
    {
        ArgumentNullException.ThrowIfNull(conflicto);

        return new ConflictoInteresDto(
            conflicto.Id,
            conflicto.PostulacionId,
            conflicto.ConvocatoriaId,
            conflicto.UsuarioDeclaranteId,
            conflicto.RolDeclarante.ACodigo(),
            conflicto.MotivoJustificado,
            conflicto.FechaDeclaracion,
            conflicto.EstadoSeguimiento.ACodigo(),
            conflicto.AsignacionReasignadaId,
            conflicto.AsignacionReemplazoId,
            conflicto.UsuarioReemplazoDelegadoId,
            conflicto.TipoDelegado?.ACodigo(),
            conflicto.FechaDelegacion,
            conflicto.Irreversible,
            conflicto.Version);
    }
}
