using Ascenso.Plataforma.Domain.Comunicaciones.Entidades;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;

namespace Ascenso.Plataforma.Domain.Interfaces;

/// <summary>
/// Puerto de persistencia para los plazos vigilados de evaluación del comité.
/// </summary>
public interface IPlazoVigiladoRepository
{
    /// <summary>Serializa el alta, el cierre y el recordatorio de una suspensión en la transacción actual.</summary>
    Task BloquearRevisionSuspensionAsync(Guid suspensionId, CancellationToken ct = default);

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

    /// <summary>Plazos aún no cumplidos de un tipo y referencia, para cualquier destinatario (RF-30).</summary>
    Task<IReadOnlyList<PlazoVigilado>> ListarPendientesPorReferenciaAsync(
        TipoPlazoVencimiento tipoPlazo,
        Guid referenciaId,
        CancellationToken ct = default);

    /// <summary>Plazos aún no cumplidos asociados a una beca, de cualquier tipo (RF-30).</summary>
    Task<IReadOnlyList<PlazoVigilado>> ListarPendientesPorBecaAsync(
        Guid becaId,
        CancellationToken ct = default);

    Task AgregarAsync(PlazoVigilado plazo, CancellationToken ct = default);
}
