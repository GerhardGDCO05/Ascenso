using Ascenso.Programas.Application.Programas.Comandos.ExpirarReservasPendientes;
using Hangfire;

namespace Ascenso.Programas.Infrastructure.Adapters.Trabajos;

/// <summary>
/// Trabajo recurrente de Hangfire que libera reservas pendientes cuyo TTL expiró.
/// </summary>
public sealed class ExpirarReservasPendientesJob
{
    private readonly ExpirarReservasPendientesCommandHandler _handler;

    public ExpirarReservasPendientesJob(ExpirarReservasPendientesCommandHandler handler)
    {
        _handler = handler ?? throw new ArgumentNullException(nameof(handler));
    }

    [DisableConcurrentExecution(timeoutInSeconds: 300)]
    public Task<int> EjecutarAsync(CancellationToken cancellationToken = default)
        => _handler.HandleAsync(
            new ExpirarReservasPendientesCommand(ExpirarReservasPendientesCommand.UsuarioSistemaPorDefecto),
            cancellationToken);
}
