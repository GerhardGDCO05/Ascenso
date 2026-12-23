using Ascenso.Auditoria.Domain.Historial.Agregados;

namespace Ascenso.Auditoria.Domain.Interfaces;

/// <summary>
/// Puerto de escritura del historial del becario. Solo agrega hechos: no existe
/// ninguna operación de actualización ni de borrado.
/// </summary>
public interface IEventoHistorialBecarioRepository
{
    Task<bool> ExistePorEventoOrigenAsync(Guid eventoOrigenId, CancellationToken cancellationToken = default);

    Task AgregarAsync(EventoHistorialBecario evento, CancellationToken cancellationToken = default);
}
