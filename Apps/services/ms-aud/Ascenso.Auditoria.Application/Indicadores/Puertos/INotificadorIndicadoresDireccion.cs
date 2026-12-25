namespace Ascenso.Auditoria.Application.Indicadores.Puertos;

/// <summary>
/// Notificación push ligera difundida a la Dirección tras confirmar cambios reales en
/// las proyecciones de indicadores (RF-40 / HU 40.1). No contiene PII (<c>RN-AUD-02</c>).
/// </summary>
public sealed record IndicadorDireccionActualizadoNotificacion(
    Guid ProgramaBecaId,
    Guid PeriodoAcademicoId,
    DateTimeOffset UltimaActualizacionTiempoRealUtc,
    string TipoEvento);

/// <summary>
/// Puerto de salida para difundir actualizaciones de indicadores de Dirección en tiempo real.
/// </summary>
public interface INotificadorIndicadoresDireccion
{
    Task NotificarActualizacionAsync(
        IndicadorDireccionActualizadoNotificacion notificacion,
        CancellationToken cancellationToken = default);
}
