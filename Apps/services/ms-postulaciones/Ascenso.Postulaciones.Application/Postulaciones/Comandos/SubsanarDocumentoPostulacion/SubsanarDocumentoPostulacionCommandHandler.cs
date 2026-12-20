using Ascenso.Postulaciones.Application.Auditoria.Eventos;
using Ascenso.Postulaciones.Application.Auditoria.Interfaces;
using Ascenso.Postulaciones.Application.Common;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Application.Postulaciones.DTOs;
using Ascenso.Postulaciones.Domain.Borradores.Servicios;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Postulaciones.Eventos;
using FluentValidation;

namespace Ascenso.Postulaciones.Application.Postulaciones.Comandos.SubsanarDocumentoPostulacion;

public sealed class SubsanarDocumentoPostulacionCommandHandler
{
    private readonly IUsuarioActual _usuarioActual;
    private readonly IPostulanteRepository _postulanteRepository;
    private readonly IPostulacionRepository _postulacionRepository;
    private readonly IConvocatoriasClient _convocatoriasClient;
    private readonly IAlmacenamientoArchivosBorrador _almacenamiento;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IPublicadorAuditoria _publicadorAuditoria;
    private readonly IRegistradorFalloAuditoria _registradorFalloAuditoria;
    private readonly IPublicadorEventosPostulacion _publicadorEventos;
    private readonly TimeProvider _timeProvider;
    private readonly IValidator<SubsanarDocumentoPostulacionCommand> _validator;

    public SubsanarDocumentoPostulacionCommandHandler(
        IUsuarioActual usuarioActual,
        IPostulanteRepository postulanteRepository,
        IPostulacionRepository postulacionRepository,
        IConvocatoriasClient convocatoriasClient,
        IAlmacenamientoArchivosBorrador almacenamiento,
        IUnitOfWork unitOfWork,
        IPublicadorAuditoria publicadorAuditoria,
        IRegistradorFalloAuditoria registradorFalloAuditoria,
        IPublicadorEventosPostulacion publicadorEventos,
        TimeProvider timeProvider,
        IValidator<SubsanarDocumentoPostulacionCommand> validator)
    {
        _usuarioActual = usuarioActual ?? throw new ArgumentNullException(nameof(usuarioActual));
        _postulanteRepository = postulanteRepository ?? throw new ArgumentNullException(nameof(postulanteRepository));
        _postulacionRepository = postulacionRepository ?? throw new ArgumentNullException(nameof(postulacionRepository));
        _convocatoriasClient = convocatoriasClient ?? throw new ArgumentNullException(nameof(convocatoriasClient));
        _almacenamiento = almacenamiento ?? throw new ArgumentNullException(nameof(almacenamiento));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _publicadorAuditoria = publicadorAuditoria ?? throw new ArgumentNullException(nameof(publicadorAuditoria));
        _registradorFalloAuditoria = registradorFalloAuditoria ?? throw new ArgumentNullException(nameof(registradorFalloAuditoria));
        _publicadorEventos = publicadorEventos ?? throw new ArgumentNullException(nameof(publicadorEventos));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
    }

    public async Task<DocumentoPostulacionDto> HandleAsync(
        SubsanarDocumentoPostulacionCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var usuarioId = _usuarioActual.ObtenerUsuarioIdRequerido();

        var postulante = await _postulanteRepository.ObtenerPorUsuarioIdAsync(usuarioId, cancellationToken)
            ?? throw new PostulacionNoEncontradaException();

        var postulacion = await _postulacionRepository.ObtenerParaActualizarPorIdAsync(
            command.PostulacionId,
            cancellationToken);

        if (postulacion is null || postulacion.PostulanteId != postulante.Id)
        {
            throw new PostulacionNoEncontradaException();
        }

        if (postulacion.Estado != EstadoPostulacion.EnVerificacion)
        {
            throw new PostulacionNoEnVerificacionException(
                "Solo es posible subsanar documentos mientras la postulación se encuentre en estado EN_VERIFICACION.");
        }

        var documentoActual = postulacion.Documentos
            .SingleOrDefault(d => d.DocumentoRequeridoId == command.DocumentoRequeridoId)
            ?? throw new DocumentoSoporteNoEncontradoException(
                "El documento solicitado no existe en la postulación.");

        var ahora = _timeProvider.GetUtcNow();

        var habilitadoPorEstado = documentoActual.Estado == EstadoDocumentoPostulacion.Rechazado
            || (documentoActual.Estado == EstadoDocumentoPostulacion.NoSubsanado && !documentoActual.Congelado);

        if (!habilitadoPorEstado)
        {
            throw new DocumentoNoSubsanableException();
        }

        if (!documentoActual.FechaLimiteCorreccion.HasValue
            || ahora.ToUniversalTime() > documentoActual.FechaLimiteCorreccion.Value)
        {
            throw new PlazoSubsanacionVencidoException();
        }

        // Nota RN-POS-03: no se bloquea por cierre global de la convocatoria si ahora <= fechaLimiteCorreccion.
        var convocatoria = await _convocatoriasClient.ObtenerPorIdAsync(
            postulacion.ConvocatoriaId,
            cancellationToken)
            ?? throw new ConvocatoriaNoEncontradaException();

        var requisito = convocatoria.DocumentosRequeridos
            .SingleOrDefault(d => d.Id == command.DocumentoRequeridoId)
            ?? throw new DocumentoSoporteNoEncontradoException(
                "El documento requerido indicado no pertenece a la convocatoria de la postulación.");

        using var buffer = await LeerContenidoAcotadoAsync(
            command.Contenido,
            (int)(ValidadorArchivoSoporte.TamanioMaximoPermitidoBytes + 1),
            cancellationToken);

        var bytes = buffer.ToArray();
        var encabezado = bytes.AsSpan(0, Math.Min(16, bytes.Length));

        var mimeNormalizado = ValidadorArchivoSoporte.Validar(
            requisito,
            command.NombreArchivoOriginal,
            command.TipoMime,
            bytes.LongLength,
            encabezado);

        buffer.Position = 0;

        var siguienteVersion = documentoActual.VersionActual + 1;
        var extension = ResolverExtension(command.NombreArchivoOriginal, mimeNormalizado);
        var rutaLogica = $"postulaciones/{postulacion.Id:D}/{requisito.Id:D}/v{siguienteVersion}/{Guid.CreateVersion7():D}{extension}";

        var almacenado = await _almacenamiento.SubirAsync(
            buffer,
            mimeNormalizado,
            rutaLogica,
            cancellationToken);

        var documentoActualizado = postulacion.SubsanarDocumento(
            requisito.Id,
            command.NombreArchivoOriginal,
            mimeNormalizado,
            almacenado.TamanioBytes,
            almacenado.RutaAlmacenamiento,
            almacenado.HashSha256,
            usuarioId,
            ahora);

        try
        {
            await _unitOfWork.GuardarCambiosAsync(cancellationToken);
        }
        catch
        {
            // Limpia únicamente el archivo huérfano recién subido; jamás borra versiones históricas previas.
            await IntentarEliminarArchivoAsync(almacenado.RutaAlmacenamiento, CancellationToken.None);
            throw;
        }

        try
        {
            await _publicadorAuditoria.PublicarRevisionDocumentalAsync(
                new EventoAuditoriaRevisionDocumental(
                    EventoAuditoriaRevisionDocumental.AccionDocumentoSubsanado,
                    postulacion.Id,
                    postulacion.CodigoPostulacion,
                    requisito.Id,
                    postulacion.ConvocatoriaId,
                    usuarioId,
                    postulacion.Estado.ACodigo(),
                    $"Versión {documentoActualizado.VersionActual}",
                    documentoActualizado.FechaLimiteCorreccion,
                    ahora),
                cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _registradorFalloAuditoria.RegistrarErrorPublicacion(
                EventoAuditoriaRevisionDocumental.AccionDocumentoSubsanado,
                postulacion.Id,
                ex);
        }

        var evento = postulacion.EventosDominio
            .OfType<DocumentoPostulacionSubsanadoEvento>()
            .LastOrDefault();

        if (evento is not null)
        {
            try
            {
                await _publicadorEventos.PublicarDocumentoSubsanadoAsync(evento, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _registradorFalloAuditoria.RegistrarErrorPublicacion(
                    nameof(DocumentoPostulacionSubsanadoEvento),
                    postulacion.Id,
                    ex);
            }
        }

        return documentoActualizado.ADto(ahora, postulacion.Estado);
    }

    private async Task IntentarEliminarArchivoAsync(string rutaAlmacenamiento, CancellationToken cancellationToken)
    {
        try
        {
            await _almacenamiento.EliminarAsync(rutaAlmacenamiento, cancellationToken);
        }
        catch
        {
            // Limpieza best-effort de archivo huérfano tras fallo de persistencia.
        }
    }

    private static async Task<MemoryStream> LeerContenidoAcotadoAsync(
        Stream origen,
        int limiteBytes,
        CancellationToken cancellationToken)
    {
        var destino = new MemoryStream();
        var buffer = new byte[16 * 1024];
        var total = 0;

        while (total < limiteBytes)
        {
            var porLeer = Math.Min(buffer.Length, limiteBytes - total);
            var leidos = await origen.ReadAsync(buffer.AsMemory(0, porLeer), cancellationToken);
            if (leidos == 0)
            {
                break;
            }

            destino.Write(buffer, 0, leidos);
            total += leidos;
        }

        return destino;
    }

    private static string ResolverExtension(string nombreArchivo, string mime)
    {
        var ext = Path.GetExtension(nombreArchivo);
        if (!string.IsNullOrWhiteSpace(ext) && ext.Length <= 10)
        {
            return ext.ToLowerInvariant();
        }

        return mime switch
        {
            "application/pdf" => ".pdf",
            "image/jpeg" => ".jpg",
            "image/png" => ".png",
            _ => ".bin"
        };
    }
}
