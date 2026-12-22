namespace Ascenso.Auditoria.Application.Historial.Comandos.RegistrarHitoPausa;

/// <summary>
/// Hito de pausa o aplazamiento recibido de MS-BEC (RF-27): solicitud, aprobación o
/// reactivación. Solo trae identificadores; el resto de las claves se toma del historial.
/// </summary>
public sealed record RegistrarHitoPausaCommand(
    Guid EventoOrigenId,
    Guid CorrelacionId,
    DateTimeOffset FechaHecho,
    Guid BecaId,
    Guid PausaId,
    string? EstadoAnterior,
    string EstadoNuevo,
    string MotivoJustificado);
