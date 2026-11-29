namespace Ascenso.Postulaciones.Application.ConflictosInteres.DTOs;

/// <summary>
/// Representación de salida de un conflicto de interés declarado (omite ipOrigen y PII).
/// </summary>
public sealed record class ConflictoInteresDto(
    Guid Id,
    Guid PostulacionId,
    Guid ConvocatoriaId,
    Guid UsuarioDeclaranteId,
    string RolDeclarante,
    string MotivoJustificado,
    DateTimeOffset FechaDeclaracion,
    string EstadoSeguimiento,
    Guid? AsignacionReasignadaId,
    Guid? AsignacionReemplazoId,
    Guid? UsuarioReemplazoDelegadoId,
    string? TipoDelegado,
    DateTimeOffset? FechaDelegacion,
    bool Irreversible,
    int Version);
