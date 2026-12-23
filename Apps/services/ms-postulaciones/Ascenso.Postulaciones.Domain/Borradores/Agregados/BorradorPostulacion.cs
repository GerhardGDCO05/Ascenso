using Ascenso.Postulaciones.Domain.Borradores.Entidades;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;

namespace Ascenso.Postulaciones.Domain.Borradores.Agregados;

/// <summary>
/// Espacio temporal de trabajo previo al envío formal de una postulación (DEC-01).
/// Conserva el UUID que promoverá a <c>Postulacion</c> al completarse la carga de documentos.
/// </summary>
public sealed class BorradorPostulacion : AggregateRoot
{
    private readonly List<DocumentoSoporteBorrador> _documentos = [];

    private BorradorPostulacion()
    {
    }

    private BorradorPostulacion(
        Guid postulanteId,
        Guid convocatoriaId,
        Guid programaBecaId,
        Guid periodoAcademicoId,
        Guid usuarioCreacionId,
        DateTimeOffset fechaCreacion)
        : base(UuidV7.Nuevo(), fechaCreacion, usuarioCreacionId)
    {
        PostulanteId = postulanteId;
        ConvocatoriaId = convocatoriaId;
        ProgramaBecaId = programaBecaId;
        PeriodoAcademicoId = periodoAcademicoId;
        Estado = EstadoBorrador.EnProgreso;
    }

    public Guid PostulanteId { get; private set; }

    public Guid ConvocatoriaId { get; private set; }

    public Guid ProgramaBecaId { get; private set; }

    public Guid PeriodoAcademicoId { get; private set; }

    public EstadoBorrador Estado { get; private set; }

    public IReadOnlyCollection<DocumentoSoporteBorrador> Documentos => _documentos.AsReadOnly();

    public static BorradorPostulacion Crear(
        Guid postulanteId,
        Guid convocatoriaId,
        Guid programaBecaId,
        Guid periodoAcademicoId,
        Guid usuarioCreacionId,
        DateTimeOffset fechaCreacion)
    {
        if (postulanteId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del postulante es obligatorio.", nameof(postulanteId));
        }

        if (convocatoriaId == Guid.Empty)
        {
            throw new ArgumentException("El identificador de la convocatoria es obligatorio.", nameof(convocatoriaId));
        }

        if (programaBecaId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del programa de becas es obligatorio.", nameof(programaBecaId));
        }

        if (periodoAcademicoId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del periodo académico es obligatorio.", nameof(periodoAcademicoId));
        }

        if (usuarioCreacionId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del usuario creador es obligatorio.", nameof(usuarioCreacionId));
        }

        return new BorradorPostulacion(
            postulanteId,
            convocatoriaId,
            programaBecaId,
            periodoAcademicoId,
            usuarioCreacionId,
            fechaCreacion);
    }

    public bool EstaEnProgreso() => Estado == EstadoBorrador.EnProgreso;

    public bool FueEnviado() => Estado == EstadoBorrador.Enviado;

    public bool FueDescartado() => Estado == EstadoBorrador.Descartado;

    public DocumentoSoporteBorrador? ObtenerDocumento(Guid documentoRequeridoId)
        => _documentos.SingleOrDefault(d => d.DocumentoRequeridoId == documentoRequeridoId);

    /// <summary>
    /// Registra o reemplaza atómicamente el archivo asociado a un requisito documental.
    /// Retorna la ruta previa en almacenamiento si hubo reemplazo para limpieza posterior.
    /// </summary>
    public (DocumentoSoporteBorrador Documento, string? RutaAnterior) RegistrarOReemplazarDocumento(
        Guid documentoRequeridoId,
        string nombreArchivoOriginal,
        string tipoMime,
        long tamanioBytes,
        string rutaAlmacenamiento,
        string hashSha256,
        Guid usuarioModificacionId,
        DateTimeOffset fechaCarga)
    {
        AsegurarEnProgreso();

        var existente = _documentos.SingleOrDefault(d => d.DocumentoRequeridoId == documentoRequeridoId);
        if (existente is not null)
        {
            var rutaAnterior = existente.RutaAlmacenamiento;
            existente.ReemplazarArchivo(
                nombreArchivoOriginal,
                tipoMime,
                tamanioBytes,
                rutaAlmacenamiento,
                hashSha256,
                usuarioModificacionId,
                fechaCarga);

            ActualizarAuditoria(usuarioModificacionId, fechaCarga);
            return (existente, rutaAnterior);
        }

        var nuevo = DocumentoSoporteBorrador.Crear(
            Id,
            documentoRequeridoId,
            nombreArchivoOriginal,
            tipoMime,
            tamanioBytes,
            rutaAlmacenamiento,
            hashSha256,
            usuarioModificacionId,
            fechaCarga);

        _documentos.Add(nuevo);
        ActualizarAuditoria(usuarioModificacionId, fechaCarga);

        return (nuevo, null);
    }

    /// <summary>
    /// Elimina el documento cargado para un requisito específico y retorna su ruta para limpieza.
    /// </summary>
    public string EliminarDocumento(
        Guid documentoRequeridoId,
        Guid usuarioModificacionId,
        DateTimeOffset fechaModificacion)
    {
        AsegurarEnProgreso();

        var existente = _documentos.SingleOrDefault(d => d.DocumentoRequeridoId == documentoRequeridoId)
            ?? throw new DocumentoSoporteNoEncontradoException();

        var rutaEliminada = existente.RutaAlmacenamiento;
        _documentos.Remove(existente);
        ActualizarAuditoria(usuarioModificacionId, fechaModificacion);

        return rutaEliminada;
    }

    public void MarcarComoEnviado(Guid usuarioModificacionId, DateTimeOffset fechaModificacion)
    {
        if (Estado != EstadoBorrador.EnProgreso)
        {
            throw new BorradorNoEditableException(
                "Solo un borrador en progreso puede marcarse como enviado.");
        }

        Estado = EstadoBorrador.Enviado;
        ActualizarAuditoria(usuarioModificacionId, fechaModificacion);
    }

    /// <summary>
    /// Descarta lógicamente el borrador (conservando trazabilidad de auditoría),
    /// limpia los documentos adjuntos y retorna sus rutas en almacenamiento para borrado físico.
    /// </summary>
    public IReadOnlyList<string> Descartar(Guid usuarioModificacionId, DateTimeOffset fechaModificacion)
    {
        AsegurarEnProgreso();

        var rutasEliminadas = _documentos
            .Select(d => d.RutaAlmacenamiento)
            .ToArray();

        _documentos.Clear();
        Estado = EstadoBorrador.Descartado;
        ActualizarAuditoria(usuarioModificacionId, fechaModificacion);

        return rutasEliminadas;
    }

    /// <summary>
    /// Reactiva un borrador descartado previamente para permitir al postulante iniciar de nuevo
    /// respetando la unicidad por postulante y convocatoria.
    /// </summary>
    public void Reactivar(Guid usuarioModificacionId, DateTimeOffset fechaModificacion)
    {
        if (Estado != EstadoBorrador.Descartado)
        {
            throw new BorradorNoEditableException(
                "Solo un borrador descartado puede reactivarse.");
        }

        Estado = EstadoBorrador.EnProgreso;
        ActualizarAuditoria(usuarioModificacionId, fechaModificacion);
    }

    public void AsegurarEnProgreso()
    {
        if (!EstaEnProgreso())
        {
            throw new BorradorNoEditableException();
        }
    }
}
