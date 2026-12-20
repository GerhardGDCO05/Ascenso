namespace Ascenso.Postulaciones.Application.Auditoria.Eventos;

/// <summary>
/// Evento de auditoría RF-35 emitido tras acciones de revisión documental,
/// subsanación, vencimiento o reapertura excepcional (sin PII).
/// </summary>
public sealed record class EventoAuditoriaRevisionDocumental(
    string Accion,
    Guid PostulacionId,
    string CodigoPostulacion,
    Guid? DocumentoRequeridoId,
    Guid ConvocatoriaId,
    Guid UsuarioActorId,
    string EstadoPostulacionResultante,
    string? Detalle,
    DateTimeOffset? FechaLimiteCorreccionUtc,
    DateTimeOffset FechaUtc)
{
    public const string AccionDocumentoAprobado = "DOCUMENTO_POSTULACION_APROBADO";
    public const string AccionDocumentoRechazado = "DOCUMENTO_POSTULACION_RECHAZADO";
    public const string AccionDocumentoSubsanado = "DOCUMENTO_POSTULACION_SUBSANADO";
    public const string AccionSubsanacionReabierta = "SUBSANACION_DOCUMENTAL_REABIERTA";
    public const string AccionSubsanacionVencida = "SUBSANACION_DOCUMENTAL_VENCIDA";
    public const string AccionElegibilidadDictaminada = "VERIFICACION_ELEGIBILIDAD_DICTAMINADA";
    public const string AccionElegibilidadAnuladaPorExcepcion = "ELEGIBILIDAD_ANULADA_POR_EXCEPCION";
    public const string AccionPostulacionRetirada = "POSTULACION_RETIRADA_VOLUNTARIAMENTE";
}
