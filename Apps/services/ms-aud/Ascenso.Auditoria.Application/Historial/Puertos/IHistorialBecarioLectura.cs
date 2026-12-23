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

    /// <summary>
    /// Todas las becas de la persona, en cualquier programa y periodo, con su último estado.
    /// </summary>
    Task<IReadOnlyList<EstadoBecaDto>> ObtenerEstadosBecasAsync(
        Guid postulanteEstudianteId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Becas de un programa y/o periodo con su último estado, paginadas.
    /// </summary>
    Task<PaginaResultado<EstadoBecaDto>> BuscarBecasAsync(
        Guid? programaBecaId,
        Guid? periodoAcademicoId,
        int pagina,
        int tamanoPagina,
        CancellationToken cancellationToken = default);
}
