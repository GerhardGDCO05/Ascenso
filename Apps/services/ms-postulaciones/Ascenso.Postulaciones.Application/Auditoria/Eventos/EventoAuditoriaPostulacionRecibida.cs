namespace Ascenso.Postulaciones.Application.Auditoria.Eventos;

/// <summary>
/// Evento de auditoría RF-35 emitido tras confirmar el envío formal de una postulación.
/// No incluye PII ni datos socioeconómicos del postulante (RN-PLT-05).
/// </summary>
public sealed record class EventoAuditoriaPostulacionRecibida(
    string Accion,
    Guid PostulacionId,
    string CodigoPostulacion,
    Guid BorradorPostulacionId,
    Guid PostulanteId,
    Guid ConvocatoriaId,
    Guid UsuarioActorId,
    int CantidadDocumentosCongelados,
    DateTimeOffset FechaEnvioUtc)
{
    public const string NombreAccion = "POSTULACION_RECIBIDA";
}
