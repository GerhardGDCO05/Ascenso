using Ascenso.Postulaciones.Application.Postulaciones.Comandos.VencerSubsanacionDocumentos;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Ascenso.Postulaciones.Infrastructure.Adapters;

/// <summary>
/// Servicio en segundo plano nativo de .NET (sin Hangfire) que transiciona automáticamente
/// las subsanaciones documentales vencidas hacia NO_SUBSANADO / NO_ELEGIBLE.
/// </summary>
public sealed class VencerSubsanacionDocumentosJob : BackgroundService
{
    private static readonly Action<ILogger, int, Exception?> _logCicloCompletado =
        LoggerMessage.Define<int>(
            LogLevel.Information,
            new EventId(3410, nameof(EjecutarCicloAsync)),
            "Ciclo de vencimiento de subsanación documental completado. Postulaciones vencidas: {Cantidad}.");

    private static readonly Action<ILogger, Exception?> _logErrorCiclo =
        LoggerMessage.Define(
            LogLevel.Error,
            new EventId(3411, nameof(EjecutarCicloAsync)),
            "Error al ejecutar el ciclo periódico de vencimiento de subsanación documental.");

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly OpcionesSubsanacionDocumentos _opciones;
    private readonly ILogger<VencerSubsanacionDocumentosJob> _logger;

    public VencerSubsanacionDocumentosJob(
        IServiceScopeFactory scopeFactory,
        OpcionesSubsanacionDocumentos opciones,
        ILogger<VencerSubsanacionDocumentosJob> logger)
    {
        _scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
        _opciones = opciones ?? throw new ArgumentNullException(nameof(opciones));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<int> EjecutarCicloAsync(CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var handler = scope.ServiceProvider.GetRequiredService<VencerSubsanacionDocumentosCommandHandler>();
        var vencidas = await handler.HandleAsync(new VencerSubsanacionDocumentosCommand(), cancellationToken);

        if (vencidas > 0)
        {
            _logCicloCompletado(_logger, vencidas, null);
        }

        return vencidas;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_opciones.JobHabilitado)
        {
            return;
        }

        var intervalo = TimeSpan.FromSeconds(Math.Max(5, _opciones.IntervaloSegundos));
        using var timer = new PeriodicTimer(intervalo);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await EjecutarCicloAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logErrorCiclo(_logger, ex);
            }
        }
    }
}
