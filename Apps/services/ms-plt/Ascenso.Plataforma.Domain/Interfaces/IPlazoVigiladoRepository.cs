using Ascenso.Plataforma.Domain.Comunicaciones.Entidades;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;

namespace Ascenso.Plataforma.Domain.Interfaces;

/// <summary>
/// Puerto de persistencia para los plazos vigilados de evaluación del comité.
/// </summary>
public interface IPlazoVigiladoRepository
{
    Task<bool> ExisteAsync(
        TipoPlazoVencimiento tipoPlazo,
        Guid referenciaId,
        Guid usuarioDestinatarioId,
        CancellationToken ct = default);

    Task<PlazoVigilado?> ObtenerPorClaveAsync(
        TipoPlazoVencimiento tipoPlazo,
        Guid referenciaId,
        Guid usuarioDestinatarioId,
        CancellationToken ct = default);

    Task<IReadOnlyList<PlazoVigilado>> ListarPendientesVigentesAsync(
        TipoPlazoVencimiento tipoPlazo,
        DateOnly fechaDesde,
        CancellationToken ct = default);

    Task<IReadOnlyList<PlazoVigilado>> ListarPendientesPorBecaYPeriodoAsync(
        Guid becaId,
        Guid periodoAcademicoId,
        CancellationToken ct = default);

    Task AgregarAsync(PlazoVigilado plazo, CancellationToken ct = default);
}
