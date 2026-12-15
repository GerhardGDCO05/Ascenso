using Ascenso.Postulaciones.Application.Auditoria.Eventos;

namespace Ascenso.Postulaciones.Application.Auditoria.Interfaces;

/// <summary>
/// Puerto de salida para publicar eventos de auditoría RF-35 hacia MS-AUD (DEC-08).
/// </summary>
public interface IPublicadorAuditoria
{
    Task PublicarConflictoInteresRegistradoAsync(
        EventoConflictoInteresRegistrado evento,
        CancellationToken cancellationToken = default);

    Task PublicarDelegadoConflictoAsignadoAsync(
        EventoDelegadoConflictoAsignado evento,
        CancellationToken cancellationToken = default);

    Task PublicarPostulacionRecibidaAsync(
        EventoAuditoriaPostulacionRecibida evento,
        CancellationToken cancellationToken = default);

    Task PublicarRevisionDocumentalAsync(
        EventoAuditoriaRevisionDocumental evento,
        CancellationToken cancellationToken = default);
}
