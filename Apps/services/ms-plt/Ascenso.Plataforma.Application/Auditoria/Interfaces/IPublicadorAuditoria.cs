using Ascenso.Plataforma.Application.Auditoria.Eventos;

namespace Ascenso.Plataforma.Application.Auditoria.Interfaces;

/// <summary>
/// Puerto de salida para publicar eventos de auditoría RF-35 hacia MS-AUD.
/// </summary>
public interface IPublicadorAuditoria
{
    Task PublicarEventoAsync(
        EventoAuditoriaPlataforma evento,
        CancellationToken cancellationToken = default);
}
