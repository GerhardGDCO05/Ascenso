using Ascenso.Auditoria.Domain.Auditoria.Agregados;

namespace Ascenso.Auditoria.Domain.Interfaces;

/// <summary>
/// Puerto de persistencia de la bitácora. Solo permite leer y agregar
/// eslabones: no existe ninguna operación de actualización ni de borrado.
/// </summary>
public interface IRegistroAuditoriaRepository
{
    /// <summary>
    /// Bloquea la cadena dentro de la transacción actual para serializar
    /// las escrituras concurrentes (C1).
    /// </summary>
    Task BloquearCadenaAsync(CancellationToken cancellationToken = default);

    Task<RegistroAuditoria?> ObtenerUltimoEslabonAsync(CancellationToken cancellationToken = default);

    Task<bool> ExistePorEventoOrigenAsync(Guid eventoOrigenId, CancellationToken cancellationToken = default);

    Task AgregarAsync(RegistroAuditoria registro, CancellationToken cancellationToken = default);
}
