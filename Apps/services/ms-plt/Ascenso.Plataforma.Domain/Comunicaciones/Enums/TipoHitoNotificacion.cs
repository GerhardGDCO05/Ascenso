namespace Ascenso.Plataforma.Domain.Comunicaciones.Enums;

/// <summary>
/// Hitos de negocio que originan una notificación dentro del módulo de comunicaciones.
/// </summary>
public enum TipoHitoNotificacion
{
    AsignacionComite = 1,
    RecordatorioEvaluacionComite = 2,
    ReporteAcademicoEntregado = 3,
    AlertaReporteAcademicoTardio = 4,
    EvaluacionPermanenciaIncumplimiento = 5,
    ConsecuenciaPermanenciaAplicada = 6
}
