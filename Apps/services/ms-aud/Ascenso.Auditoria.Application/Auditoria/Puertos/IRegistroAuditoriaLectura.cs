using Ascenso.Auditoria.Application.Auditoria.Consultas.ObtenerRegistrosAuditoria;
using Ascenso.Auditoria.Application.Comun;
using Ascenso.Auditoria.Domain.Auditoria.Agregados;

namespace Ascenso.Auditoria.Application.Auditoria.Puertos;

/// <summary>
/// Puerto de lectura de la bitácora (lado de consulta CQRS-Lite, HU-35B).
/// </summary>
public interface IRegistroAuditoriaLectura
{
    Task<PaginaResultado<RegistroAuditoriaDto>> BuscarAsync(
        FiltroRegistrosAuditoria filtro,
        int pagina,
        int tamanoPagina,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<RegistroAuditoria>> ObtenerTramoAsync(
        long desdeSecuencia,
        int cantidad,
        CancellationToken cancellationToken = default);
}
