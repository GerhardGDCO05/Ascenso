using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;

namespace Ascenso.Postulaciones.Domain.Postulaciones.Entidades;

/// <summary>
/// Registro inmutable append-only de cada versión cargada o subsanada de un <see cref="DocumentoPostulacion"/>.
/// </summary>
public sealed class HistorialDocumentoPostulacion : EntidadInmutable
{
    private HistorialDocumentoPostulacion()
    {
    }

    private HistorialDocumentoPostulacion(
        Guid id,
        Guid documentoPostulacionId,
        int numeroVersion,
        string nombreArchivoOriginal,
        string tipoMime,
        long tamanioBytes,
        string rutaAlmacenamiento,
        string hashSha256,
        EstadoDocumentoPostulacion estado,
        string? observacion,
        DateTimeOffset fechaRegistroUtc,
        Guid usuarioActorId,
        Guid correlacionId)
        : base(id, fechaRegistroUtc, usuarioActorId, correlacionId)
    {
        DocumentoPostulacionId = documentoPostulacionId;
        NumeroVersion = numeroVersion;
        NombreArchivoOriginal = nombreArchivoOriginal;
        TipoMime = tipoMime;
        TamanioBytes = tamanioBytes;
        RutaAlmacenamiento = rutaAlmacenamiento;
        HashSha256 = hashSha256;
        Estado = estado;
        Observacion = observacion;
    }

    public Guid DocumentoPostulacionId { get; private set; }

    public int NumeroVersion { get; private set; }

    public string NombreArchivoOriginal { get; private set; } = string.Empty;

    public string TipoMime { get; private set; } = string.Empty;

    public long TamanioBytes { get; private set; }

    public string RutaAlmacenamiento { get; private set; } = string.Empty;

    public string HashSha256 { get; private set; } = string.Empty;

    public EstadoDocumentoPostulacion Estado { get; private set; }

    public string? Observacion { get; private set; }

    internal static HistorialDocumentoPostulacion Crear(
        Guid documentoPostulacionId,
        int numeroVersion,
        string nombreArchivoOriginal,
        string tipoMime,
        long tamanioBytes,
        string rutaAlmacenamiento,
        string hashSha256,
        EstadoDocumentoPostulacion estado,
        string? observacion,
        Guid usuarioActorId,
        Guid postulacionId,
        DateTimeOffset fechaRegistro)
    {
        if (documentoPostulacionId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del documento es obligatorio.", nameof(documentoPostulacionId));
        }

        if (numeroVersion <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(numeroVersion), "El número de versión debe ser mayor que cero.");
        }

        var fechaUtc = fechaRegistro.ToUniversalTime();

        return new HistorialDocumentoPostulacion(
            UuidV7.Nuevo(fechaUtc),
            documentoPostulacionId,
            numeroVersion,
            nombreArchivoOriginal.Trim(),
            tipoMime.Trim().ToLowerInvariant(),
            tamanioBytes,
            rutaAlmacenamiento.Trim(),
            hashSha256.Trim().ToLowerInvariant(),
            estado,
            string.IsNullOrWhiteSpace(observacion) ? null : observacion.Trim(),
            fechaUtc,
            usuarioActorId,
            postulacionId);
    }
}
