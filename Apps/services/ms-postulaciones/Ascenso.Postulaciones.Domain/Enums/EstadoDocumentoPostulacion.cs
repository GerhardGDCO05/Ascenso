namespace Ascenso.Postulaciones.Domain.Enums;

/// <summary>
/// Los 6 estados oficiales de revisión y subsanación de un documento de postulación según DDD V7.
/// </summary>
public enum EstadoDocumentoPostulacion
{
    Cargado,
    EnRevision,
    Aprobado,
    Rechazado,
    Corregido,
    NoSubsanado
}
