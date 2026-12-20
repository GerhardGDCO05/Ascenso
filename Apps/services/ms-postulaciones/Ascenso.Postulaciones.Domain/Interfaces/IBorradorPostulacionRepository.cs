using Ascenso.Postulaciones.Domain.Borradores.Agregados;

namespace Ascenso.Postulaciones.Domain.Interfaces;

/// <summary>
/// Puerto de persistencia para el agregado <see cref="BorradorPostulacion"/>.
/// </summary>
public interface IBorradorPostulacionRepository
{
    Task<BorradorPostulacion?> ObtenerPorIdAsync(
        Guid borradorId,
        CancellationToken cancellationToken = default);

    Task<BorradorPostulacion?> ObtenerParaActualizarPorIdAsync(
        Guid borradorId,
        CancellationToken cancellationToken = default);

    Task<BorradorPostulacion?> ObtenerPorPostulanteYConvocatoriaAsync(
        Guid postulanteId,
        Guid convocatoriaId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<BorradorPostulacion>> ListarPorPostulanteAsync(
        Guid postulanteId,
        CancellationToken cancellationToken = default);

    Task AgregarAsync(
        BorradorPostulacion borrador,
        CancellationToken cancellationToken = default);
}
