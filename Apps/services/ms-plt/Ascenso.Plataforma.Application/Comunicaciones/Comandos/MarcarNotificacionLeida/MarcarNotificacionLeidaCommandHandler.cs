using Ascenso.Plataforma.Application.Common;
using Ascenso.Plataforma.Application.Interfaces;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Interfaces;

namespace Ascenso.Plataforma.Application.Comunicaciones.Comandos.MarcarNotificacionLeida;

/// <summary>
/// Marca como leída una notificación perteneciente al usuario autenticado (404 si no existe o es ajena).
/// </summary>
public sealed class MarcarNotificacionLeidaCommandHandler
{
    private readonly INotificacionRepository _notificacionRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IUsuarioActual _usuarioActual;
    private readonly TimeProvider _timeProvider;

    public MarcarNotificacionLeidaCommandHandler(
        INotificacionRepository notificacionRepository,
        IUnitOfWork unitOfWork,
        IUsuarioActual usuarioActual,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(notificacionRepository);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(usuarioActual);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _notificacionRepository = notificacionRepository;
        _unitOfWork = unitOfWork;
        _usuarioActual = usuarioActual;
        _timeProvider = timeProvider;
    }

    public async Task EjecutarAsync(
        MarcarNotificacionLeidaCommand command,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var usuarioId = _usuarioActual.ObtenerUsuarioIdRequerido();
        var notificacion = await _notificacionRepository.ObtenerPorIdAsync(command.NotificacionId, ct)
            ?? throw new NotificacionNoEncontradaException(command.NotificacionId);

        notificacion.MarcarLeida(usuarioId, _timeProvider.GetUtcNow());
        await _unitOfWork.GuardarCambiosAsync(ct);
    }
}
