using Ascenso.Auditoria.Application.Indicadores.Puertos;

namespace Ascenso.Auditoria.Infrastructure.Adapters.Indicadores;

/// <summary>
/// Implementación no-op de respaldo registrada con <c>TryAddSingleton</c> en Infraestructura
/// para permitir construir el contenedor sin host web (por ejemplo, en <c>ReporteriaAisladaTests</c>).
/// En <c>Ascenso.Auditoria.Api</c> se reemplaza por el adaptador SignalR.
/// </summary>
public sealed class NotificadorIndicadoresDireccionNoOp : INotificadorIndicadoresDireccion
{
    public Task NotificarActualizacionAsync(
        IndicadorDireccionActualizadoNotificacion notificacion,
        CancellationToken cancellationToken = default)
        => Task.CompletedTask;
}
