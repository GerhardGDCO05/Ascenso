using Ascenso.Becas.Application.Desembolsos;
using Ascenso.Becas.Application.Excepciones;
using Ascenso.Becas.Application.Otorgamiento.Comandos.CicloVidaBeca;
using Ascenso.Becas.Application.Otorgamiento.Puertos;
using Ascenso.Becas.Application.Pausas.Comandos;
using Ascenso.Becas.Application.SeguimientoAcademico.Comandos.AplicarConsecuenciaPermanencia;
using Ascenso.Becas.Infrastructure.Dependencias;
using Ascenso.Becas.Infrastructure.Adapters.Observabilidad;
using Hangfire;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Ascenso.Becas.Infrastructure.Adapters.Trabajos;

/// <summary>Reanuda transiciones sin OTP con la misma clave financiera tras una caída.</summary>
public sealed class ReconciliarMovimientosFinancierosJob
{
    private static readonly Action<ILogger, string, Exception?> _pendiente =
        LoggerMessage.Define<string>(LogLevel.Warning,
            new EventId(1, nameof(ReconciliarMovimientosFinancierosJob)),
            "El movimiento financiero {Clave} permanece pendiente de coordinación.");

    private readonly IIntencionMovimientoFinancieroStore _intenciones;
    private readonly IServiceProvider _proveedor;
    private readonly IOptions<OpcionesTrabajosHangfire> _opciones;
    private readonly ILogger<ReconciliarMovimientosFinancierosJob> _logger;

    public ReconciliarMovimientosFinancierosJob(
        IIntencionMovimientoFinancieroStore intenciones,
        IServiceProvider proveedor,
        IOptions<OpcionesTrabajosHangfire> opciones,
        ILogger<ReconciliarMovimientosFinancierosJob> logger)
    {
        _intenciones = intenciones ?? throw new ArgumentNullException(nameof(intenciones));
        _proveedor = proveedor ?? throw new ArgumentNullException(nameof(proveedor));
        _opciones = opciones ?? throw new ArgumentNullException(nameof(opciones));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    [Queue(RegistroHangfire.ColaCritica)]
    public Task Ejecutar(CancellationToken cancellationToken = default)
        => TelemetriaHangfire.EjecutarAsync(nameof(ReconciliarMovimientosFinancierosJob),
            () => EjecutarAsync(cancellationToken));

    private async Task EjecutarAsync(CancellationToken cancellationToken)
    {
        var limite = Math.Max(1, _opciones.Value.LimiteOfertasPorReconciliacion);
        string? despuesDe = null;
        while (true)
        {
            var claves = await _intenciones.ListarPendientesAsync(
                limite, despuesDe, cancellationToken);
            if (claves.Count == 0)
                break;
            foreach (var clave in claves)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var intencion = await _intenciones.ObtenerAsync(clave, cancellationToken);
                if (intencion is null)
                    continue;
                try
                {
                    if (intencion.Suspension is not null)
                        await _proveedor.GetRequiredService<CasosUsoCicloVidaBeca>()
                            .HandleAsync(intencion.Suspension, cancellationToken);
                    else if (intencion.Reanudacion is not null)
                        await _proveedor.GetRequiredService<CasosUsoCicloVidaBeca>()
                            .HandleAsync(intencion.Reanudacion, cancellationToken);
                    else if (intencion.EvaluacionPausa is not null)
                        await _proveedor.GetRequiredService<CasosUsoPausa>()
                            .HandleAsync(intencion.EvaluacionPausa, cancellationToken);
                    else if (intencion.ReactivacionPausa is not null)
                        await _proveedor.GetRequiredService<CasosUsoPausa>()
                            .HandleAsync(intencion.ReactivacionPausa, cancellationToken);
                    else if (intencion.ConsecuenciaAcademica is not null)
                        await _proveedor.GetRequiredService<AplicarConsecuenciaPermanenciaHandler>()
                            .HandleAsync(intencion.ConsecuenciaAcademica,
                            cancellationToken);
                    else if (intencion.ConfirmacionDesembolso is { OtpConsumido: true })
                        await _proveedor.GetRequiredService<CasosUsoDesembolso>()
                            .ReconciliarConfirmacionDesembolsoAsync(intencion, cancellationToken);
                    else if (intencion.Revocacion is { OtpConsumido: true })
                        await _proveedor.GetRequiredService<CasosUsoCicloVidaBeca>()
                            .ReconciliarRevocacionAsync(intencion, cancellationToken);
                }
                catch (Exception excepcion) when (excepcion is
                    DependenciaNoDisponibleException or ConfiguracionProgramaNoDisponibleException
                    or ConflictoOperacionException or HttpRequestException)
                {
                    _pendiente(_logger, clave, null);
                }
            }
            despuesDe = claves[^1];
            if (claves.Count < limite)
                break;
        }
    }
}
