namespace Ascenso.Postulaciones.Application.Auditoria.Eventos;

/// <summary>
/// Evento de auditoría RF-35 emitido tras confirmar la asignación del delegado de un coordinador inhabilitado.
/// No incluye PII ni datos socioeconómicos del postulante (RN-PLT-05).
/// </summary>
public sealed record class EventoDelegadoConflictoAsignado(
    string Accion,
    Guid ConflictoInteresId,
    Guid PostulacionId,
    Guid ConvocatoriaId,
    Guid UsuarioActorId,
    string RolDeclarante,
    string MotivoJustificado,
    string? IpOrigen,
    string EstadoSeguimiento,
    Guid UsuarioDelegadoId,
    string TipoDelegado,
    DateTimeOffset FechaUtc)
{
    public const string NombreAccion = "DELEGADO_CONFLICTO_ASIGNADO";
}
