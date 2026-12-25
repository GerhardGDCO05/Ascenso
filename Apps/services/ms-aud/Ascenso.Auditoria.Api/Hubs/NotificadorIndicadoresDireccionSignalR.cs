using Ascenso.Auditoria.Application.Indicadores.Puertos;
using Microsoft.AspNetCore.SignalR;

namespace Ascenso.Auditoria.Api.Hubs;

/// <summary>
/// Adaptador SignalR de <see cref="INotificadorIndicadoresDireccion"/>. Difunde eventos ligeros
/// en modo best-effort: cualquier fallo se registra como advertencia sin interrumpir el consumo.
/// </summary>
public sealed partial class NotificadorIndicadoresDireccionSignalR : INotificadorIndicadoresDireccion
{
    private readonly IHubContext<IndicadoresDireccionHub> _hubContext;
    private readonly ILogger<NotificadorIndicadoresDireccionSignalR> _logger;

    public NotificadorIndicadoresDireccionSignalR(
        IHubContext<IndicadoresDireccionHub> hubContext,
        ILogger<NotificadorIndicadoresDireccionSignalR> logger)
    {
        _hubContext = hubContext ?? throw new ArgumentNullException(nameof(hubContext));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task NotificarActualizacionAsync(
        IndicadorDireccionActualizadoNotificacion notificacion,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(notificacion);

        try
        {
            await _hubContext.Clients.All
                .SendAsync(
                    IndicadoresDireccionHub.EventoIndicadoresActualizados,
                    notificacion,
                    cancellationToken)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
#pragma warning disable CA1031 // Un fallo transitorio en SignalR nunca debe hacer fallar el consumo ya confirmado.
        catch (Exception excepcion)
#pragma warning restore CA1031
        {
            ErrorDifusionIndicadores(
                excepcion,
                notificacion.ProgramaBecaId,
                notificacion.PeriodoAcademicoId,
                notificacion.TipoEvento);
        }
    }

    [LoggerMessage(
        EventId = 4001,
        Level = LogLevel.Warning,
        Message = "No se pudo difundir la actualización de indicadores de Dirección (programa={ProgramaBecaId}, periodo={PeriodoAcademicoId}, evento={TipoEvento}).")]
    private partial void ErrorDifusionIndicadores(
        Exception excepcion,
        Guid programaBecaId,
        Guid periodoAcademicoId,
        string tipoEvento);
}
