using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Ascenso.Auditoria.Infrastructure.Adapters.Reporteria;

/// <summary>
/// Recalcula en segundo plano el corte global del panel de Dirección (HU-34B), para que
/// la consulta habitual se responda sin ejecutar agregaciones en ese momento. Un fallo
/// se registra y se reintenta en el siguiente ciclo sin detener el servicio.
/// </summary>
public sealed partial class ActualizadorCorteInstitucional : BackgroundService
{
    private readonly CorteReporteInstitucional _corte;
    private readonly TimeProvider _timeProvider;
    private readonly TimeSpan _intervalo;
    private readonly ILogger<ActualizadorCorteInstitucional> _logger;

    public ActualizadorCorteInstitucional(
        CorteReporteInstitucional corte,
        OpcionesReporteria opciones,
        TimeProvider timeProvider,
        ILogger<ActualizadorCorteInstitucional> logger)
    {
        ArgumentNullException.ThrowIfNull(opciones);
        opciones.Validar();

        _corte = corte ?? throw new ArgumentNullException(nameof(corte));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _intervalo = TimeSpan.FromSeconds(opciones.IntervaloActualizacionSegundos);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var temporizador = new PeriodicTimer(_intervalo, _timeProvider);
        do
        {
            await ActualizarAsync(stoppingToken).ConfigureAwait(false);
        }
        while (await temporizador.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
    }

    private async Task ActualizarAsync(CancellationToken stoppingToken)
    {
        try
        {
            var panel = await _corte.RecalcularAsync(CorteReporteInstitucional.FiltroGlobal, stoppingToken).ConfigureAwait(false);
            CorteActualizado(panel.FechaCorte);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            throw;
        }
#pragma warning disable CA1031 // Un fallo puntual de la base no debe detener la reportería.
        catch (Exception excepcion)
#pragma warning restore CA1031
        {
            CorteFallido(excepcion);
        }
    }

    [LoggerMessage(EventId = 3401, Level = LogLevel.Information, Message = "Corte institucional actualizado con fecha de corte {FechaCorte}.")]
    private partial void CorteActualizado(DateTimeOffset fechaCorte);

    [LoggerMessage(EventId = 3402, Level = LogLevel.Warning, Message = "No se pudo actualizar el corte institucional; se reintentará en el siguiente ciclo.")]
    private partial void CorteFallido(Exception excepcion);
}
