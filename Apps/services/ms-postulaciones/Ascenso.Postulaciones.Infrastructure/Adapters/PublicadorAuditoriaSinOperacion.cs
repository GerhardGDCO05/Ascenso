using Ascenso.Postulaciones.Application.Auditoria.Eventos;
using Ascenso.Postulaciones.Application.Auditoria.Interfaces;

namespace Ascenso.Postulaciones.Infrastructure.Adapters;

/// <summary>
/// Adaptador temporal sin operación para la publicación de eventos de auditoría RF-35 (DEC-08).
/// Techo conocido: descarta los eventos en memoria; RF-35 no queda cubierto extremo a extremo hacia MS-AUD
/// (la evidencia durable local permanece en <c>postulaciones.conflictos_interes</c>).
/// Condición de reemplazo: sustituir en DI por un adaptador MassTransit/RabbitMQ bajo DEC-08 cuando se
/// autoricen los paquetes NuGet (actualizando <c>packages.lock.json</c>) y MS-AUD exponga el consumidor
/// con Idempotent Inbox.
/// </summary>
public sealed class PublicadorAuditoriaSinOperacion : IPublicadorAuditoria
{
    public Task PublicarConflictoInteresRegistradoAsync(
        EventoConflictoInteresRegistrado evento,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(evento);
        return Task.CompletedTask;
    }

    public Task PublicarDelegadoConflictoAsignadoAsync(
        EventoDelegadoConflictoAsignado evento,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(evento);
        return Task.CompletedTask;
    }

    public Task PublicarPostulacionRecibidaAsync(
        EventoAuditoriaPostulacionRecibida evento,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(evento);
        return Task.CompletedTask;
    }

    public Task PublicarRevisionDocumentalAsync(
        EventoAuditoriaRevisionDocumental evento,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(evento);
        return Task.CompletedTask;
    }
}
