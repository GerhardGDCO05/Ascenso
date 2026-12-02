using Ascenso.Postulaciones.Domain.Enums;

namespace Ascenso.Postulaciones.Application.ConflictosInteres.Comandos.RegistrarConflictoInteres;

public sealed record class RegistrarConflictoInteresCommand(
    Guid PostulacionId,
    string MotivoJustificado,
    RolConflicto? RolDeclaranteSolicitado = null,
    string? IpOrigen = null);
