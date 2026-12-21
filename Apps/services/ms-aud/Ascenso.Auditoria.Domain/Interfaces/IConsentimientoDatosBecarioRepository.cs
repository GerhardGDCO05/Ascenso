using Ascenso.Auditoria.Domain.Consentimientos.Agregados;

namespace Ascenso.Auditoria.Domain.Interfaces;

/// <summary>
/// Puerto de persistencia de los consentimientos de datos individuales (RF-33).
/// </summary>
public interface IConsentimientoDatosBecarioRepository
{
    Task<ConsentimientoDatosBecario?> ObtenerPorIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<bool> ExisteVigenteAsync(Guid becaId, Guid donanteId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ConsentimientoDatosBecario>> ListarPorPostulanteAsync(
        Guid postulanteEstudianteId,
        CancellationToken cancellationToken = default);

    /// <summary>Becas con consentimiento vigente para el donante.</summary>
    Task<IReadOnlySet<Guid>> ObtenerBecasConConsentimientoVigenteAsync(
        Guid donanteId,
        CancellationToken cancellationToken = default);

    Task AgregarAsync(ConsentimientoDatosBecario consentimiento, CancellationToken cancellationToken = default);
}
