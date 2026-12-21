using Ascenso.Auditoria.Domain.Reportes.Agregados;

namespace Ascenso.Auditoria.Domain.Interfaces;

/// <summary>
/// Puerto de escritura de la proyección de reportería. Solo agrega hechos.
/// </summary>
public interface IHechoReporteRepository
{
    Task<bool> ExistePorEventoOrigenAsync(Guid eventoOrigenId, CancellationToken cancellationToken = default);

    Task AgregarAsync(HechoReporteInstitucional hecho, CancellationToken cancellationToken = default);
}
