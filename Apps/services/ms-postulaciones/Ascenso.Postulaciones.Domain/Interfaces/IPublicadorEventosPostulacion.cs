using Ascenso.Postulaciones.Domain.Postulaciones.Eventos;

namespace Ascenso.Postulaciones.Domain.Interfaces;

/// <summary>
/// Puerto asíncrono para publicar eventos de integración del ciclo de vida de la postulación
/// después de confirmar la transacción local.
/// </summary>
public interface IPublicadorEventosPostulacion
{
    Task PublicarPostulacionRecibidaAsync(
        PostulacionRecibidaEvento evento,
        CancellationToken cancellationToken = default);
}
