namespace Ascenso.Plataforma.Application.Auditoria.Eventos;

/// <summary>
/// Evento base de auditoría RF-35 emitido tras acciones administrativas o de seguridad en MS-PLT.
/// </summary>
public sealed record class EventoAuditoriaPlataforma(
    Guid EventId,
    string Accion,
    string EntidadTipo,
    Guid EntidadId,
    Guid UsuarioActorId,
    string? Detalle,
    DateTimeOffset FechaUtc,
    Guid? CorrelationId = null,
    int VersionAgregado = 1,
    string? Motivo = null);
