using Ascenso.Postulaciones.Domain.ConflictosInteres.Agregados;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;

namespace Ascenso.Postulaciones.Domain.Interfaces;

/// <summary>
/// Puerto de persistencia y consulta del agregado <see cref="ConflictoInteres"/>.
/// </summary>
public interface IConflictoInteresRepository
{
    Task AgregarAsync(
        ConflictoInteres conflicto,
        CancellationToken cancellationToken = default);

    Task<ConflictoInteres?> ObtenerPorIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<ConflictoInteres?> ObtenerParaActualizarPorIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<bool> ExisteAsync(
        Guid usuarioDeclaranteId,
        Guid postulacionId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ConflictoInteres>> ListarPorPostulacionAsync(
        Guid postulacionId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> ListarUsuariosConConflictoPorPostulacionAsync(
        Guid postulacionId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ConflictoInteres>> ListarPendientesReemplazoPorPostulacionAsync(
        Guid postulacionId,
        CancellationToken cancellationToken = default);

    Task<PaginaResultado<ConflictoInteres>> ListarPaginadoAsync(
        Guid? convocatoriaId,
        EstadoSeguimientoConflictoInteres? estadoSeguimiento,
        int pagina,
        int tamano,
        CancellationToken cancellationToken = default);
}
