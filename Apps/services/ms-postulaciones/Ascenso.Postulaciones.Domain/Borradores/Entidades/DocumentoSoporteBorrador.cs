using Ascenso.Postulaciones.Domain.Comun;

namespace Ascenso.Postulaciones.Domain.Borradores.Entidades;

/// <summary>
/// Metadato de un documento de soporte cargado por el postulante dentro de un <see cref="Agregados.BorradorPostulacion"/>.
/// </summary>
public sealed class DocumentoSoporteBorrador : EntidadAuditable
{
    private DocumentoSoporteBorrador()
    {
    }

    private DocumentoSoporteBorrador(
        Guid id,
        Guid borradorPostulacionId,
        Guid documentoRequeridoId,
        string nombreArchivoOriginal,
        string tipoMime,
        long tamanioBytes,
        string rutaAlmacenamiento,
        string hashSha256,
        DateTimeOffset fechaCarga,
        Guid usuarioCreacionId)
        : base(id, fechaCarga, usuarioCreacionId)
    {
        BorradorPostulacionId = borradorPostulacionId;
        DocumentoRequeridoId = documentoRequeridoId;
        NombreArchivoOriginal = nombreArchivoOriginal;
        TipoMime = tipoMime;
        TamanioBytes = tamanioBytes;
        RutaAlmacenamiento = rutaAlmacenamiento;
        HashSha256 = hashSha256;
        FechaCarga = fechaCarga.ToUniversalTime();
    }

    public Guid BorradorPostulacionId { get; private set; }

    public Guid DocumentoRequeridoId { get; private set; }

    public string NombreArchivoOriginal { get; private set; } = string.Empty;

    public string TipoMime { get; private set; } = string.Empty;

    public long TamanioBytes { get; private set; }

    public string RutaAlmacenamiento { get; private set; } = string.Empty;

    public string HashSha256 { get; private set; } = string.Empty;

    public DateTimeOffset FechaCarga { get; private set; }

    internal static DocumentoSoporteBorrador Crear(
        Guid borradorPostulacionId,
        Guid documentoRequeridoId,
        string nombreArchivoOriginal,
        string tipoMime,
        long tamanioBytes,
        string rutaAlmacenamiento,
        string hashSha256,
        Guid usuarioId,
        DateTimeOffset fechaCarga)
    {
        ValidarParametros(
            borradorPostulacionId,
            documentoRequeridoId,
            nombreArchivoOriginal,
            tipoMime,
            tamanioBytes,
            rutaAlmacenamiento,
            hashSha256);

        var fechaUtc = fechaCarga.ToUniversalTime();

        return new DocumentoSoporteBorrador(
            UuidV7.Nuevo(fechaUtc),
            borradorPostulacionId,
            documentoRequeridoId,
            nombreArchivoOriginal.Trim(),
            tipoMime.Trim().ToLowerInvariant(),
            tamanioBytes,
            rutaAlmacenamiento.Trim(),
            hashSha256.Trim().ToLowerInvariant(),
            fechaUtc,
            usuarioId);
    }

    internal void ReemplazarArchivo(
        string nombreArchivoOriginal,
        string tipoMime,
        long tamanioBytes,
        string rutaAlmacenamiento,
        string hashSha256,
        Guid usuarioId,
        DateTimeOffset fechaCarga)
    {
        ValidarParametros(
            BorradorPostulacionId,
            DocumentoRequeridoId,
            nombreArchivoOriginal,
            tipoMime,
            tamanioBytes,
            rutaAlmacenamiento,
            hashSha256);

        var fechaUtc = fechaCarga.ToUniversalTime();

        NombreArchivoOriginal = nombreArchivoOriginal.Trim();
        TipoMime = tipoMime.Trim().ToLowerInvariant();
        TamanioBytes = tamanioBytes;
        RutaAlmacenamiento = rutaAlmacenamiento.Trim();
        HashSha256 = hashSha256.Trim().ToLowerInvariant();
        FechaCarga = fechaUtc;

        ActualizarAuditoria(usuarioId, fechaUtc);
    }

    private static void ValidarParametros(
        Guid borradorPostulacionId,
        Guid documentoRequeridoId,
        string nombreArchivoOriginal,
        string tipoMime,
        long tamanioBytes,
        string rutaAlmacenamiento,
        string hashSha256)
    {
        if (borradorPostulacionId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del borrador es obligatorio.", nameof(borradorPostulacionId));
        }

        if (documentoRequeridoId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del documento requerido es obligatorio.", nameof(documentoRequeridoId));
        }

        if (string.IsNullOrWhiteSpace(nombreArchivoOriginal))
        {
            throw new ArgumentException("El nombre del archivo es obligatorio.", nameof(nombreArchivoOriginal));
        }

        if (string.IsNullOrWhiteSpace(tipoMime))
        {
            throw new ArgumentException("El tipo MIME es obligatorio.", nameof(tipoMime));
        }

        if (tamanioBytes <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(tamanioBytes), "El tamaño en bytes debe ser mayor que cero.");
        }

        if (string.IsNullOrWhiteSpace(rutaAlmacenamiento))
        {
            throw new ArgumentException("La ruta de almacenamiento es obligatoria.", nameof(rutaAlmacenamiento));
        }

        if (string.IsNullOrWhiteSpace(hashSha256))
        {
            throw new ArgumentException("El hash SHA-256 es obligatorio.", nameof(hashSha256));
        }
    }
}
