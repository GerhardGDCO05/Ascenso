using Ascenso.Becas.Domain.Otorgamiento.Agregados;

namespace Ascenso.Becas.Domain.Ports;

/// <summary>
/// Puerto de persistencia del agregado <c>Beca</c>.
/// </summary>
public interface IBecaRepository
{
    /// <summary>
    /// Recupera el agregado completo, incluyendo la oferta, el compromiso y el
    /// historial de estados.
    /// </summary>
    Task<Beca?> ObtenerPorIdAsync(Guid becaId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Recupera el agregado al que pertenece una oferta. La lectura no deja
    /// entidades rastreadas para que la transacción posterior cargue el estado
    /// actualizado y aplique el bloqueo de fila.
    /// </summary>
    Task<Beca?> ObtenerPorOfertaAsync(Guid ofertaId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Agrega una nueva raíz de agregado al contexto de persistencia.
    /// </summary>
    Task AgregarAsync(Beca beca, CancellationToken cancellationToken = default);

    /// <summary>
    /// Bloquea la fila de la beca con <c>SELECT ... FOR UPDATE</c> y devuelve el
    /// agregado completo. Requiere una transacción activa.
    /// </summary>
    Task<Beca?> ObtenerBecaParaActualizarAsync(
        Guid becaId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Adquiere el bloqueo transaccional por estudiante con
    /// <c>pg_advisory_xact_lock</c>. Requiere una transacción activa.
    /// </summary>
    Task AdquirirBloqueoEstudianteAsync(
        Guid estudianteId,
        CancellationToken cancellationToken = default);

    Task<bool> ExisteAsync(Guid becaId, CancellationToken cancellationToken = default);

    Task<bool> ExisteActivaConCoberturaTotalAsync(
        Guid estudianteId,
        CancellationToken cancellationToken = default);

    Task<bool> ExisteActivaEnPeriodoAsync(
        Guid estudianteId,
        Guid periodoAcademicoId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Devuelve todas las becas activas del estudiante para aplicar la
    /// invariante de no doble beneficio con las reglas completas del dominio.
    /// </summary>
    Task<IReadOnlyList<Beca>> ObtenerActivasPorEstudianteAsync(
        Guid estudianteId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<BecaCandidataConclusion>> ObtenerActivasSinRenovacionAsync(
        int limite, Guid? ultimoId = null,
        CancellationToken cancellationToken = default);
}

public sealed record BecaCandidataConclusion(
    Guid BecaId, Guid ProgramaBecaId, Guid PeriodoOrigenId, bool UltimoPeriodo = false);
