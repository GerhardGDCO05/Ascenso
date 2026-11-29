namespace Ascenso.Postulaciones.Application.Auditoria.Eventos;

/// <summary>
/// Evento de auditoría RF-35 emitido tras confirmar el registro de un conflicto de interés.
/// No incluye PII ni datos socioeconómicos del postulante (RN-PLT-05).
/// </summary>
public sealed record class EventoConflictoInteresRegistrado(
    string Accion,
    Guid ConflictoInteresId,
    Guid PostulacionId,
    Guid ConvocatoriaId,
    Guid UsuarioActorId,
    string RolDeclarante,
    string MotivoJustificado,
    string? IpOrigen,
    string EstadoSeguimiento,
    Guid? AsignacionReasignadaId,
    Guid? AsignacionReemplazoId,
    DateTimeOffset FechaUtc)
{
    public const string NombreAccion = "CONFLICTO_INTERES_REGISTRADO";
}
