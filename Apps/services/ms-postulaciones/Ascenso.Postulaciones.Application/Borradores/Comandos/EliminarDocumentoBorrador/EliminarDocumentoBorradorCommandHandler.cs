using Ascenso.Postulaciones.Application.Common;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using FluentValidation;

namespace Ascenso.Postulaciones.Application.Borradores.Comandos.EliminarDocumentoBorrador;

public sealed class EliminarDocumentoBorradorCommandHandler
{
    private readonly IUsuarioActual _usuarioActual;
    private readonly IPostulanteRepository _postulanteRepository;
    private readonly IBorradorPostulacionRepository _borradorRepository;
    private readonly IConvocatoriasClient _convocatoriasClient;
    private readonly IAlmacenamientoArchivosBorrador _almacenamiento;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<EliminarDocumentoBorradorCommand> _validator;
    private readonly TimeProvider _timeProvider;

    public EliminarDocumentoBorradorCommandHandler(
        IUsuarioActual usuarioActual,
        IPostulanteRepository postulanteRepository,
        IBorradorPostulacionRepository borradorRepository,
        IConvocatoriasClient convocatoriasClient,
        IAlmacenamientoArchivosBorrador almacenamiento,
        IUnitOfWork unitOfWork,
        IValidator<EliminarDocumentoBorradorCommand> validator,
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

    public async Task HandleAsync(
        EliminarDocumentoBorradorCommand command,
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

        var rutaEliminada = borrador.EliminarDocumento(
            command.DocumentoRequeridoId,
            usuarioId,
            ahora);

        await _unitOfWork.GuardarCambiosAsync(cancellationToken);

        try
        {
            await _almacenamiento.EliminarAsync(rutaEliminada, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Limpieza best-effort en almacenamiento tras confirmar la eliminación en BD.
        }
    }
}
