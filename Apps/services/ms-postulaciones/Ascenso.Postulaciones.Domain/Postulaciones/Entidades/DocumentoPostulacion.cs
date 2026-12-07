using Ascenso.Postulaciones.Domain.Borradores.Entidades;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;

namespace Ascenso.Postulaciones.Domain.Postulaciones.Entidades;

/// <summary>
/// Copia congelada en modo solo lectura de un documento de soporte asociado
/// a una <see cref="Agregados.Postulacion"/> oficial enviada.
/// </summary>
public sealed class DocumentoPostulacion : EntidadAuditable
{
    private DocumentoPostulacion()
    {
    }

    private DocumentoPostulacion(
        Guid id,
        Guid postulacionId,
        Guid documentoRequeridoId,
        string nombreArchivoOriginal,
        string tipoMime,
        long tamanioBytes,
        string rutaAlmacenamiento,
        string hashSha256,
        DateTimeOffset fechaCarga,
        DateTimeOffset fechaCongelamiento,
        Guid usuarioCreacionId)
        : base(id, fechaCongelamiento, usuarioCreacionId)
    {
        PostulacionId = postulacionId;
        DocumentoRequeridoId = documentoRequeridoId;
        NombreArchivoOriginal = nombreArchivoOriginal;
        TipoMime = tipoMime;
        TamanioBytes = tamanioBytes;
        RutaAlmacenamiento = rutaAlmacenamiento;
        HashSha256 = hashSha256;
        FechaCarga = fechaCarga.ToUniversalTime();
        Congelado = true;
        Estado = EstadoDocumentoPostulacion.Congelado;
    }

    public Guid PostulacionId { get; private set; }

    public Guid DocumentoRequeridoId { get; private set; }

    public string NombreArchivoOriginal { get; private set; } = string.Empty;

    public string TipoMime { get; private set; } = string.Empty;

    public long TamanioBytes { get; private set; }

    public string RutaAlmacenamiento { get; private set; } = string.Empty;

    public string HashSha256 { get; private set; } = string.Empty;

    public DateTimeOffset FechaCarga { get; private set; }

    public bool Congelado { get; private set; }

    public EstadoDocumentoPostulacion Estado { get; private set; }

    internal static DocumentoPostulacion CongelarDesdeBorrador(
        Guid postulacionId,
        DocumentoSoporteBorrador soporte,
        Guid usuarioId,
        DateTimeOffset fechaCongelamiento)
    {
        ArgumentNullException.ThrowIfNull(soporte);

        if (postulacionId == Guid.Empty)
        {
            throw new ArgumentException("El identificador de la postulación es obligatorio.", nameof(postulacionId));
        }

        var fechaUtc = fechaCongelamiento.ToUniversalTime();

        return new DocumentoPostulacion(
            UuidV7.Nuevo(fechaUtc),
            postulacionId,
            soporte.DocumentoRequeridoId,
            soporte.NombreArchivoOriginal,
            soporte.TipoMime,
            soporte.TamanioBytes,
            soporte.RutaAlmacenamiento,
            soporte.HashSha256,
            soporte.FechaCarga,
            fechaUtc,
            usuarioId);
    }
}
