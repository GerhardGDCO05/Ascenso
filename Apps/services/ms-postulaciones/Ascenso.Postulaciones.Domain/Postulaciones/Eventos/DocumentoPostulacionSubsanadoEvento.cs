using Ascenso.Postulaciones.Domain.Comun;

namespace Ascenso.Postulaciones.Domain.Postulaciones.Eventos;

/// <summary>
/// Evento de dominio publicado cuando el postulante sube una nueva versión corregida
/// de un documento rechazado o reabierto dentro del plazo vigente (RF-03 / RF-29 / RF-30).
/// </summary>
public sealed record class DocumentoPostulacionSubsanadoEvento : EventoDominio
{
    public DocumentoPostulacionSubsanadoEvento(
        Guid postulacionId,
        string codigoPostulacion,
        Guid postulanteId,
        Guid convocatoriaId,
        Guid documentoPostulacionId,
        Guid documentoRequeridoId,
        int nuevaVersion,
        string hashSha256,
        Guid usuarioPostulanteId,
        DateTimeOffset ocurridoEn)
        : base(postulacionId, ocurridoEn)
    {
        PostulacionId = postulacionId;
        CodigoPostulacion = codigoPostulacion;
        PostulanteId = postulanteId;
        ConvocatoriaId = convocatoriaId;
        DocumentoPostulacionId = documentoPostulacionId;
        DocumentoRequeridoId = documentoRequeridoId;
        NuevaVersion = nuevaVersion;
        HashSha256 = hashSha256;
        UsuarioPostulanteId = usuarioPostulanteId;
    }

    public Guid PostulacionId { get; }

    public string CodigoPostulacion { get; }

    public Guid PostulanteId { get; }

    public Guid ConvocatoriaId { get; }

    public Guid DocumentoPostulacionId { get; }

    public Guid DocumentoRequeridoId { get; }

    public int NuevaVersion { get; }

    public string HashSha256 { get; }

    public Guid UsuarioPostulanteId { get; }
}
