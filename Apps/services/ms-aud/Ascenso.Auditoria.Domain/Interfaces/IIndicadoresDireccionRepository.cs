using Ascenso.Auditoria.Domain.Indicadores.Agregados;
using Ascenso.Auditoria.Domain.Indicadores.Entidades;

namespace Ascenso.Auditoria.Domain.Interfaces;

/// <summary>
/// Puerto de persistencia transaccional para las proyecciones de indicadores de Dirección (RF-40).
/// </summary>
public interface IIndicadoresDireccionRepository
{
    /// <summary>
    /// Registra el evento en el inbox idempotente. Retorna <c>true</c> si es nuevo; <c>false</c> si ya existía.
    /// </summary>
    Task<bool> IntentarRegistrarEventoProcesadoAsync(
        EventoProcesadoIndicador evento,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Adquiere un bloqueo transaccional determinista por <c>(programaBecaId, periodoAcademicoId)</c>
    /// para serializar el upsert de indicadores y presupuestos.
    /// </summary>
    Task AdquirirBloqueoIndicadorAsync(
        Guid programaBecaId,
        Guid periodoAcademicoId,
        CancellationToken cancellationToken = default);

    Task<IndicadorDireccion?> ObtenerIndicadorAsync(
        Guid programaBecaId,
        Guid periodoAcademicoId,
        CancellationToken cancellationToken = default);

    Task AgregarIndicadorAsync(
        IndicadorDireccion indicador,
        CancellationToken cancellationToken = default);

    Task<IndicadorDireccionPresupuesto?> ObtenerPresupuestoAsync(
        Guid programaBecaId,
        Guid periodoAcademicoId,
        string moneda,
        CancellationToken cancellationToken = default);

    Task AgregarPresupuestoAsync(
        IndicadorDireccionPresupuesto presupuesto,
        CancellationToken cancellationToken = default);

    Task<EstadoBecaIndicador?> ObtenerEstadoBecaAsync(
        Guid becaId,
        CancellationToken cancellationToken = default);

    Task AgregarEstadoBecaAsync(
        EstadoBecaIndicador estadoBeca,
        CancellationToken cancellationToken = default);

    Task<EstadoPostulacionIndicador?> ObtenerEstadoPostulacionAsync(
        Guid clavePostulacion,
        CancellationToken cancellationToken = default);

    Task AgregarEstadoPostulacionAsync(
        EstadoPostulacionIndicador estadoPostulacion,
        CancellationToken cancellationToken = default);
}
