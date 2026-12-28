using Ascenso.Plataforma.Domain.Comunicaciones.Entidades;

namespace Ascenso.Plataforma.Domain.Interfaces;

/// <summary>
/// Puerto de persistencia para el registro de deduplicación de eventos de integración procesados por <c>MS-PLT</c>.
/// </summary>
public interface IEventoIntegracionProcesadoRepository
{
    Task<bool> ExistePorEventIdAsync(Guid eventId, CancellationToken ct = default);

    Task<bool> ExisteAvisoCicloVidaBajoBloqueoAsync(string clave, CancellationToken ct = default);

    Task<bool> ExistePorClaveAsync(string clave, CancellationToken ct = default);

    Task AgregarAsync(EventoIntegracionProcesado evento, CancellationToken ct = default);
}
