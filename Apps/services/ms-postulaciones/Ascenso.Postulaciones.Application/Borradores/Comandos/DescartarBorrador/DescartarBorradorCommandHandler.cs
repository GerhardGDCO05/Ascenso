using Ascenso.Postulaciones.Application.Common;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using FluentValidation;

namespace Ascenso.Postulaciones.Application.Borradores.Comandos.DescartarBorrador;

public sealed class DescartarBorradorCommandHandler
{
    private readonly IUsuarioActual _usuarioActual;
    private readonly IPostulanteRepository _postulanteRepository;
    private readonly IBorradorPostulacionRepository _borradorRepository;
    private readonly IAlmacenamientoArchivosBorrador _almacenamiento;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<DescartarBorradorCommand> _validator;
    private readonly TimeProvider _timeProvider;

    public DescartarBorradorCommandHandler(
        IUsuarioActual usuarioActual,
        IPostulanteRepository postulanteRepository,
        IBorradorPostulacionRepository borradorRepository,
        IAlmacenamientoArchivosBorrador almacenamiento,
        IUnitOfWork unitOfWork,
        IValidator<DescartarBorradorCommand> validator,
        TimeProvider timeProvider)
    {
        _usuarioActual = usuarioActual ?? throw new ArgumentNullException(nameof(usuarioActual));
        _postulanteRepository = postulanteRepository ?? throw new ArgumentNullException(nameof(postulanteRepository));
        _borradorRepository = borradorRepository ?? throw new ArgumentNullException(nameof(borradorRepository));
        _almacenamiento = almacenamiento ?? throw new ArgumentNullException(nameof(almacenamiento));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public async Task HandleAsync(
        DescartarBorradorCommand command,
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

        if (command.VersionEsperada.HasValue && borrador.Version != command.VersionEsperada.Value)
        {
            throw new ExcepcionConflictoConcurrencia(
                "El borrador fue modificado en otra sesión. Recarga la página e intenta nuevamente.");
        }

        var rutasEliminadas = borrador.Descartar(usuarioId, _timeProvider.GetUtcNow());

        await _unitOfWork.GuardarCambiosAsync(cancellationToken);

        foreach (var ruta in rutasEliminadas)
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
                // Limpieza best-effort en almacenamiento tras confirmar el descarte en BD.
            }
        }
    }
}
