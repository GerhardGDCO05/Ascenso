using Ascenso.Auditoria.Domain.AuditoriaExterna.Agregados;

namespace Ascenso.Auditoria.Domain.Interfaces;

/// <summary>
/// Puerto de persistencia de las plantillas de exportación para auditoría externa (HU-36A).
/// </summary>
public interface IPlantillaExportacionRepository
{
    Task<PlantillaExportacionAuditoria?> ObtenerPorIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<bool> ExisteActivaConNombreAsync(string nombre, Guid? excluirId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PlantillaExportacionAuditoria>> ListarAsync(bool soloActivas, CancellationToken cancellationToken = default);

    Task AgregarAsync(PlantillaExportacionAuditoria plantilla, CancellationToken cancellationToken = default);
}
