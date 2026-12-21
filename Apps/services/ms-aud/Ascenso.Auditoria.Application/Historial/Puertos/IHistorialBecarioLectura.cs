using Ascenso.Auditoria.Application.Comun;
using Ascenso.Auditoria.Application.Historial.Consultas;

namespace Ascenso.Auditoria.Application.Historial.Puertos;

/// <summary>
/// Puerto de lectura del historial del becario (lado de consulta de CQRS-Lite).
/// </summary>
public interface IHistorialBecarioLectura
{
    /// <summary>
    /// Hechos de un postulante o becario ordenados del más reciente al más antiguo.
    /// </summary>
    Task<PaginaResultado<HechoHistorialDto>> ObtenerPorPostulanteAsync(
        Guid postulanteEstudianteId,
        Guid? periodoAcademicoId,
        int pagina,
        int tamanoPagina,
        CancellationToken cancellationToken = default);
}
