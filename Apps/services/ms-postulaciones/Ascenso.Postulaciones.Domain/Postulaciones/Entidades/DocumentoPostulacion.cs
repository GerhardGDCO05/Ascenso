using Ascenso.Postulaciones.Domain.Borradores.Entidades;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;

namespace Ascenso.Postulaciones.Domain.Postulaciones.Entidades;

/// <summary>
/// Documento de soporte asociado a una <see cref="Agregados.Postulacion"/> oficial enviada,
/// con control de revisión manual, versionado inmutable y congelamiento en modo solo lectura.
/// </summary>
public sealed class DocumentoPostulacion : EntidadAuditable
{
    private readonly List<HistorialDocumentoPostulacion> _historial = [];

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
        Estado = EstadoDocumentoPostulacion.Cargado;
        VersionActual = 1;

        _historial.Add(
            HistorialDocumentoPostulacion.Crear(
                id,
                numeroVersion: 1,
                nombreArchivoOriginal,
                tipoMime,
                tamanioBytes,
                rutaAlmacenamiento,
                hashSha256,
                EstadoDocumentoPostulacion.Cargado,
                observacion: null,
                usuarioCreacionId,
                postulacionId,
                fechaCongelamiento));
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

    public int VersionActual { get; private set; }

    public string? MotivoRechazo { get; private set; }

    public DateTimeOffset? FechaLimiteCorreccion { get; private set; }

    public Guid? UsuarioRevisorId { get; private set; }

    public DateTimeOffset? FechaRevision { get; private set; }

    public IReadOnlyCollection<HistorialDocumentoPostulacion> Historial => _historial.AsReadOnly();

    public bool PuedeSubsanarseEn(DateTimeOffset ahora)
    {
        var habilitadoPorEstado = Estado == EstadoDocumentoPostulacion.Rechazado
            || (Estado == EstadoDocumentoPostulacion.NoSubsanado && !Congelado);

        return habilitadoPorEstado
            && FechaLimiteCorreccion.HasValue
            && ahora.ToUniversalTime() <= FechaLimiteCorreccion.Value;
    }

    public bool TienePlazoVencidoEn(DateTimeOffset ahora)
    {
        var pendienteDeSubsanacion = Estado == EstadoDocumentoPostulacion.Rechazado
            || (Estado == EstadoDocumentoPostulacion.NoSubsanado && !Congelado);

        return pendienteDeSubsanacion
            && FechaLimiteCorreccion.HasValue
            && ahora.ToUniversalTime() > FechaLimiteCorreccion.Value;
    }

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

    internal void Aprobar(Guid coordinadorId, DateTimeOffset ahora)
    {
        if (Estado is EstadoDocumentoPostulacion.Rechazado or EstadoDocumentoPostulacion.NoSubsanado)
        {
            throw new DocumentoNoSubsanableException(
                "No es posible aprobar un documento rechazado o no subsanado sin recibir primero su corrección.");
        }

        var ahoraUtc = ahora.ToUniversalTime();
        Estado = EstadoDocumentoPostulacion.Aprobado;
        Congelado = true;
        MotivoRechazo = null;
        FechaLimiteCorreccion = null;
        UsuarioRevisorId = coordinadorId;
        FechaRevision = ahoraUtc;
        ActualizarAuditoria(coordinadorId, ahoraUtc);
    }

    internal void Rechazar(
        string motivoRechazo,
        DateTimeOffset fechaLimiteCorreccion,
        Guid coordinadorId,
        DateTimeOffset ahora)
    {
        if (string.IsNullOrWhiteSpace(motivoRechazo))
        {
            throw new MotivoRechazoInvalidoException();
        }

        var ahoraUtc = ahora.ToUniversalTime();
        var limiteUtc = fechaLimiteCorreccion.ToUniversalTime();

        if (limiteUtc <= ahoraUtc)
        {
            throw new MotivoRechazoInvalidoException(
                "La fecha límite de corrección debe ser posterior a la fecha y hora actuales.");
        }

        Estado = EstadoDocumentoPostulacion.Rechazado;
        Congelado = false;
        MotivoRechazo = motivoRechazo.Trim();
        FechaLimiteCorreccion = limiteUtc;
        UsuarioRevisorId = coordinadorId;
        FechaRevision = ahoraUtc;
        ActualizarAuditoria(coordinadorId, ahoraUtc);
    }

    internal void Subsanar(
        string nombreArchivoOriginal,
        string tipoMime,
        long tamanioBytes,
        string rutaAlmacenamiento,
        string hashSha256,
        Guid usuarioId,
        DateTimeOffset ahora)
    {
        var habilitadoPorEstado = Estado == EstadoDocumentoPostulacion.Rechazado
            || (Estado == EstadoDocumentoPostulacion.NoSubsanado && !Congelado);

        if (!habilitadoPorEstado)
        {
            throw new DocumentoNoSubsanableException();
        }

        var ahoraUtc = ahora.ToUniversalTime();
        if (!FechaLimiteCorreccion.HasValue || ahoraUtc > FechaLimiteCorreccion.Value)
        {
            throw new PlazoSubsanacionVencidoException();
        }

        VersionActual += 1;
        NombreArchivoOriginal = nombreArchivoOriginal.Trim();
        TipoMime = tipoMime.Trim().ToLowerInvariant();
        TamanioBytes = tamanioBytes;
        RutaAlmacenamiento = rutaAlmacenamiento.Trim();
        HashSha256 = hashSha256.Trim().ToLowerInvariant();
        FechaCarga = ahoraUtc;
        Estado = EstadoDocumentoPostulacion.Corregido;
        Congelado = true;

        _historial.Add(
            HistorialDocumentoPostulacion.Crear(
                Id,
                VersionActual,
                NombreArchivoOriginal,
                TipoMime,
                TamanioBytes,
                RutaAlmacenamiento,
                HashSha256,
                EstadoDocumentoPostulacion.Corregido,
                observacion: "Subsanación cargada por el postulante",
                usuarioId,
                PostulacionId,
                ahoraUtc));

        ActualizarAuditoria(usuarioId, ahoraUtc);
    }

    internal void MarcarNoSubsanado(Guid usuarioSistemaId, DateTimeOffset ahora)
    {
        var ahoraUtc = ahora.ToUniversalTime();
        Estado = EstadoDocumentoPostulacion.NoSubsanado;
        Congelado = true;
        ActualizarAuditoria(usuarioSistemaId, ahoraUtc);
    }

    internal void ReabrirParaSubsanacion(
        DateTimeOffset nuevaFechaLimiteCorreccion,
        Guid coordinadorId,
        DateTimeOffset ahora)
    {
        var ahoraUtc = ahora.ToUniversalTime();
        Congelado = false;
        FechaLimiteCorreccion = nuevaFechaLimiteCorreccion.ToUniversalTime();
        UsuarioRevisorId = coordinadorId;
        FechaRevision = ahoraUtc;
        ActualizarAuditoria(coordinadorId, ahoraUtc);
    }
}
