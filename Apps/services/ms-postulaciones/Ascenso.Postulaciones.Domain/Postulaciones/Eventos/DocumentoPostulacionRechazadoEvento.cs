using Ascenso.Postulaciones.Domain.Comun;

namespace Ascenso.Postulaciones.Domain.Postulaciones.Eventos;

/// <summary>
/// Evento de dominio publicado cuando el coordinador rechaza un documento de postulación
/// con motivo obligatorio y fecha límite de corrección (RF-03 / RF-29 / RF-30).
/// </summary>
public sealed record class DocumentoPostulacionRechazadoEvento : EventoDominio
{
    public DocumentoPostulacionRechazadoEvento(
        Guid postulacionId,
        string codigoPostulacion,
        Guid postulanteId,
        Guid convocatoriaId,
        Guid documentoPostulacionId,
        Guid documentoRequeridoId,
        string motivoRechazo,
        DateTimeOffset fechaLimiteCorreccion,
        Guid coordinadorId,
        DateTimeOffset ocurridoEn)
        : base(postulacionId, ocurridoEn)
    {
        PostulacionId = postulacionId;
        CodigoPostulacion = codigoPostulacion;
        PostulanteId = postulanteId;
        ConvocatoriaId = convocatoriaId;
        DocumentoPostulacionId = documentoPostulacionId;
        DocumentoRequeridoId = documentoRequeridoId;
        MotivoRechazo = motivoRechazo;
        FechaLimiteCorreccion = fechaLimiteCorreccion.ToUniversalTime();
        CoordinadorId = coordinadorId;
    }

    public Guid PostulacionId { get; }

    public string CodigoPostulacion { get; }

    public Guid PostulanteId { get; }

    public Guid ConvocatoriaId { get; }

    public Guid DocumentoPostulacionId { get; }

    public Guid DocumentoRequeridoId { get; }

    public string MotivoRechazo { get; }

    public DateTimeOffset FechaLimiteCorreccion { get; }

    public Guid CoordinadorId { get; }
}
