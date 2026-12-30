using Ascenso.Becas.Application.Despacho;
using Ascenso.Becas.Application.Excepciones;
using Ascenso.Becas.Application.Renovacion.Comandos.EvaluarRenovacion;
using Ascenso.Becas.Application.Renovacion.Dtos;
using Ascenso.Becas.Application.Renovacion.Puertos;
using Ascenso.Becas.Infrastructure.Adapters.Observabilidad;
using Ascenso.Becas.Infrastructure.Dependencias;
using Hangfire;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Ascenso.Becas.Infrastructure.Adapters.Trabajos;

/// <summary>Reintenta aprobaciones cuya reserva remota o confirmación local quedó incierta.</summary>
public sealed class ReconciliarAprobacionesRenovacionJob
{
    private static readonly Action<ILogger, Guid, Exception?> _pendiente =
        LoggerMessage.Define<Guid>(LogLevel.Warning,
            new EventId(1, nameof(ReconciliarAprobacionesRenovacionJob)),
            "La aprobación de renovación {SolicitudId} permanece pendiente.");

    private readonly IIntencionAprobacionRenovacionStore _intenciones;
    private readonly ICommandDispatcher _despachador;
    private readonly IOptions<OpcionesTrabajosHangfire> _opciones;
    private readonly ILogger<ReconciliarAprobacionesRenovacionJob> _logger;

    public ReconciliarAprobacionesRenovacionJob(
        IIntencionAprobacionRenovacionStore intenciones,
        ICommandDispatcher despachador,
        IOptions<OpcionesTrabajosHangfire> opciones,
        ILogger<ReconciliarAprobacionesRenovacionJob> logger)
    {
        _intenciones = intenciones ?? throw new ArgumentNullException(nameof(intenciones));
        _despachador = despachador ?? throw new ArgumentNullException(nameof(despachador));
        _opciones = opciones ?? throw new ArgumentNullException(nameof(opciones));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    [Queue(RegistroHangfire.ColaCritica)]
    public Task Ejecutar(CancellationToken cancellationToken = default)
        => TelemetriaHangfire.EjecutarAsync(
            nameof(ReconciliarAprobacionesRenovacionJob),
            () => EjecutarAsync(cancellationToken));

    private async Task EjecutarAsync(CancellationToken cancellationToken)
    {
        var limite = Math.Max(1,
            _opciones.Value.LimiteRenovacionesPorReconciliacion);
        Guid? despuesDe = null;
        while (true)
        {
            var ids = await _intenciones.ListarPendientesAsync(limite,
                despuesDe, cancellationToken);
            if (ids.Count == 0)
                break;
            foreach (var id in ids)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var intencion = await _intenciones.ObtenerAsync(id, cancellationToken);
                if (intencion is null)
                    continue;
                try
                {
                    await _despachador.EnviarAsync<EvaluarRenovacionCommand,
                        SolicitudRenovacionDto>(new EvaluarRenovacionCommand(
                            id, true, intencion.MotivoDecision), cancellationToken);
                }
                catch (Exception error) when (error is
                    DependenciaNoDisponibleException or ConflictoOperacionException
                    or ConfiguracionProgramaNoDisponibleException or HttpRequestException
                    or ReservaPresupuestoRechazadaException)
                {
                    _pendiente(_logger, id, null);
                }
            }
            despuesDe = ids[^1];
            if (ids.Count < limite)
                break;
        }
    }
}
