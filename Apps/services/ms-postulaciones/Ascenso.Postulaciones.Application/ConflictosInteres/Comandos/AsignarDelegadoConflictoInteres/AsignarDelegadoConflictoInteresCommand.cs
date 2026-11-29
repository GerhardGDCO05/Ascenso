using Ascenso.Postulaciones.Domain.Enums;

namespace Ascenso.Postulaciones.Application.ConflictosInteres.Comandos.AsignarDelegadoConflictoInteres;

public sealed record class AsignarDelegadoConflictoInteresCommand(
    Guid PostulacionId,
    Guid ConflictoInteresId,
    Guid UsuarioDelegadoId,
    TipoDelegado TipoDelegado,
    string? IpOrigen = null);
