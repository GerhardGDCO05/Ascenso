using Ascenso.Postulaciones.Domain.Comun;

namespace Ascenso.Postulaciones.Domain.Postulaciones.Eventos;

/// <summary>
/// Evento de dominio publicado cuando el coordinador ejecuta la reapertura excepcional
/// de subsanación documental sobre una postulación NO_ELEGIBLE por causa documental (DEC-09 / RF-35).
/// </summary>
public sealed record class SubsanacionDocumentalReabiertaEvento : EventoDominio
{
    public SubsanacionDocumentalReabiertaEvento(
        Guid postulacionId,
        string codigoPostulacion,
        Guid postulanteId,
        Guid convocatoriaId,
        string justificacion,
        DateTimeOffset nuevaFechaLimiteCorreccion,
        IReadOnlyList<Guid> documentosReabiertosIds,
        Guid coordinadorId,
        DateTimeOffset ocurridoEn)
        : base(postulacionId, ocurridoEn)
    {
        PostulacionId = postulacionId;
        CodigoPostulacion = codigoPostulacion;
        PostulanteId = postulanteId;
        ConvocatoriaId = convocatoriaId;
        Justificacion = justificacion;
        NuevaFechaLimiteCorreccion = nuevaFechaLimiteCorreccion.ToUniversalTime();
        DocumentosReabiertosIds = documentosReabiertosIds.ToArray();
        CoordinadorId = coordinadorId;
    }

    public Guid PostulacionId { get; }

    public string CodigoPostulacion { get; }

    public Guid PostulanteId { get; }

    public Guid ConvocatoriaId { get; }

    public string Justificacion { get; }

    public DateTimeOffset NuevaFechaLimiteCorreccion { get; }

    public IReadOnlyList<Guid> DocumentosReabiertosIds { get; }

    public Guid CoordinadorId { get; }
}
