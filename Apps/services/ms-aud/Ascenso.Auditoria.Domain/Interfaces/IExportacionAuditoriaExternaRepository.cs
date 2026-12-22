using Ascenso.Auditoria.Domain.AuditoriaExterna.Agregados;

namespace Ascenso.Auditoria.Domain.Interfaces;

/// <summary>
/// Puerto de persistencia de las constancias de paquetes de auditoría externa (HU-36B).
/// </summary>
public interface IExportacionAuditoriaExternaRepository
{
    Task<ExportacionAuditoriaExterna?> ObtenerPorIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task AgregarAsync(ExportacionAuditoriaExterna exportacion, CancellationToken cancellationToken = default);
}
