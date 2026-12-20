using Ascenso.Postulaciones.Application.Borradores.DTOs;
using Ascenso.Postulaciones.Application.Common;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Domain.Borradores.Servicios;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using FluentValidation;

namespace Ascenso.Postulaciones.Application.Borradores.Comandos.CargarDocumentoBorrador;

public sealed class CargarDocumentoBorradorCommandHandler
{
    private readonly IUsuarioActual _usuarioActual;
    private readonly IPostulanteRepository _postulanteRepository;
    private readonly IBorradorPostulacionRepository _borradorRepository;
    private readonly IConvocatoriasClient _convocatoriasClient;
    private readonly IAlmacenamientoArchivosBorrador _almacenamiento;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<CargarDocumentoBorradorCommand> _validator;
    private readonly TimeProvider _timeProvider;

    public CargarDocumentoBorradorCommandHandler(
        IUsuarioActual usuarioActual,
        IPostulanteRepository postulanteRepository,
        IBorradorPostulacionRepository borradorRepository,
        IConvocatoriasClient convocatoriasClient,
        IAlmacenamientoArchivosBorrador almacenamiento,
        IUnitOfWork unitOfWork,
        IValidator<CargarDocumentoBorradorCommand> validator,
        TimeProvider timeProvider)
    {
        _usuarioActual = usuarioActual ?? throw new ArgumentNullException(nameof(usuarioActual));
        _postulanteRepository = postulanteRepository ?? throw new ArgumentNullException(nameof(postulanteRepository));
        _borradorRepository = borradorRepository ?? throw new ArgumentNullException(nameof(borradorRepository));
        _convocatoriasClient = convocatoriasClient ?? throw new ArgumentNullException(nameof(convocatoriasClient));
        _almacenamiento = almacenamiento ?? throw new ArgumentNullException(nameof(almacenamiento));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public async Task<DocumentoSoporteBorradorDto> HandleAsync(
        CargarDocumentoBorradorCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var usuarioId = _usuarioActual.ObtenerUsuarioIdRequerido();

        var postulante = await _postulanteRepository
            .ObtenerPorUsuarioIdAsync(usuarioId, cancellationToken);

        if (postulante is null)
        {
            throw new BorradorNoEncontradoException();
        }

        var borrador = await _borradorRepository
            .ObtenerParaActualizarPorIdAsync(command.BorradorId, cancellationToken);

        if (borrador is null || borrador.PostulanteId != postulante.Id)
        {
            throw new BorradorNoEncontradoException();
        }

        borrador.AsegurarEnProgreso();

        var ahora = _timeProvider.GetUtcNow();

        var convocatoria = await _convocatoriasClient
            .ObtenerPorIdAsync(borrador.ConvocatoriaId, cancellationToken);

        if (convocatoria is null || !convocatoria.EsVisibleParaPostulantes())
        {
            throw new ConvocatoriaNoEncontradaException();
        }

        if (!convocatoria.EstaAbiertaEn(ahora))
        {
            throw new ConvocatoriaCerradaException(
                "La convocatoria se encuentra cerrada o fuera de su ventana de recepción.");
        }

        var requisito = convocatoria.DocumentosRequeridos
            .SingleOrDefault(d => d.Id == command.DocumentoRequeridoId)
            ?? throw new DocumentoSoporteNoEncontradoException(
                "El documento requerido indicado no pertenece a la convocatoria del borrador.");

        using var buffer = await LeerContenidoAcotadoAsync(
            command.Contenido,
            ValidadorArchivoSoporte.TamanioMaximoPermitidoBytes + 1,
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

        var extension = ResolverExtension(command.NombreArchivoOriginal, mimeNormalizado);
        var rutaLogica = $"borradores/{borrador.Id:D}/{requisito.Id:D}/{Guid.CreateVersion7():D}{extension}";

        var almacenado = await _almacenamiento.SubirAsync(
            buffer,
            mimeNormalizado,
            rutaLogica,
            cancellationToken);

        var (documento, rutaAnterior) = borrador.RegistrarOReemplazarDocumento(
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
            await IntentarEliminarSilenciosamenteAsync(almacenado.RutaAlmacenamiento, cancellationToken);
            throw;
        }

        if (!string.IsNullOrWhiteSpace(rutaAnterior))
        {
            await IntentarEliminarSilenciosamenteAsync(rutaAnterior, cancellationToken);
        }

        return documento.ADto();
    }

    private static async Task<MemoryStream> LeerContenidoAcotadoAsync(
        Stream origen,
        long maximoBytesLectura,
        CancellationToken cancellationToken)
    {
        var destino = new MemoryStream();
        var buffer = new byte[81920];
        long totalLeido = 0;

        while (totalLeido < maximoBytesLectura)
        {
            var porLeer = (int)Math.Min(buffer.Length, maximoBytesLectura - totalLeido);
            var leidos = await origen.ReadAsync(buffer.AsMemory(0, porLeer), cancellationToken);
            if (leidos == 0)
            {
                break;
            }

            await destino.WriteAsync(buffer.AsMemory(0, leidos), cancellationToken);
            totalLeido += leidos;
        }

        return destino;
    }

    private static string ResolverExtension(string nombreArchivo, string mime)
    {
        var extension = Path.GetExtension(nombreArchivo)?.Trim().ToLowerInvariant();
        if (!string.IsNullOrWhiteSpace(extension) && extension.Length <= 10)
        {
            return extension;
        }

        return mime switch
        {
            "application/pdf" => ".pdf",
            "image/jpeg" => ".jpg",
            "image/png" => ".png",
            _ => string.Empty
        };
    }

    private async Task IntentarEliminarSilenciosamenteAsync(string ruta, CancellationToken cancellationToken)
    {
        try
        {
            await _almacenamiento.EliminarAsync(ruta, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Limpieza best-effort en almacenamiento; el fallo no debe revertir una persistencia ya confirmada.
        }
    }
}
