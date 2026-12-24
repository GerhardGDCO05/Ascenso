using Ascenso.Postulaciones.Domain.Interfaces.Contratos;
using Ascenso.Postulaciones.Domain.Postulaciones.Agregados;

namespace Ascenso.Postulaciones.Domain.Interfaces;

/// <summary>
/// Repositorio del agregado <see cref="Postulacion"/>.
/// </summary>
public interface IPostulacionRepository
{
    Task<Postulacion?> ObtenerPorIdAsync(
        Guid postulacionId,
        CancellationToken cancellationToken = default);

    Task<Postulacion?> ObtenerParaActualizarPorIdAsync(
        Guid postulacionId,
        CancellationToken cancellationToken = default);

    Task<Postulacion?> ObtenerPorPostulanteYConvocatoriaAsync(
        Guid postulanteId,
        Guid convocatoriaId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Postulacion>> ListarPorPostulanteAsync(
        Guid postulanteId,
        CancellationToken cancellationToken = default);

    Task<ResultadoListadoPostulacionesEquipo> ListarPaginadoEquipoAsync(
        FiltroListadoPostulacionesEquipo filtro,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Postulacion>> ListarConSubsanacionVencidaAsync(
        DateTimeOffset ahoraUtc,
        CancellationToken cancellationToken = default);

    Task AgregarAsync(
        Postulacion postulacion,
        CancellationToken cancellationToken = default);
}
