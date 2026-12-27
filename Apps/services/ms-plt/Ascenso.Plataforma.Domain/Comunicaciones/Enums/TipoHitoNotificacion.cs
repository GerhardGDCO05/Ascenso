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
    ConsecuenciaPermanenciaAplicada = 6,

    // RF-29 (HU-29A): hitos del ciclo de vida del postulante y del becario.
    PostulacionRecibida = 7,
    DocumentoPostulacionRechazado = 8,
    SubsanacionDocumentalReabierta = 9,
    PostulacionElegible = 10,
    PostulacionNoElegible = 11,
    OfertaBecaEmitida = 12,
    BecaActivada = 13,
    DesembolsoConfirmado = 14,
    DesembolsoFallido = 15,
    BecaSuspendida = 16,
    BecaReactivada = 17,
    BecaRenovada = 18,
    BecaFinalizada = 19,
    CompromisoBecarioRechazado = 20,

    // RF-30 (HU-30A): recordatorio preventivo de un plazo del postulante o becario.
    RecordatorioPlazoBecario = 21
}
