namespace Ascenso.Plataforma.Domain.Comunicaciones.Enums;

/// <summary>
/// Tipos de plazos de vencimiento vigilados por el motor de recordatorios de plataforma.
/// </summary>
public enum TipoPlazoVencimiento
{
    EvaluacionComite = 1,
    EntregaReporteAcademico = 2,

    // RF-30 (HU-30A): plazos del postulante y del becario.
    SubsanacionDocumental = 3,
    AceptacionOferta = 4,
    SolicitudRenovacion = 5,
    RevisionSuspension = 6
}
