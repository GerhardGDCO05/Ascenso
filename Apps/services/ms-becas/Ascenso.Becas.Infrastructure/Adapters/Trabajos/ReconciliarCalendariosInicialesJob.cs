using Ascenso.Becas.Application.Desembolsos.GenerarCalendarioInicial;
using Ascenso.Becas.Application.Despacho;
using Ascenso.Becas.Application.Excepciones;
using Ascenso.Becas.Domain.Enums;
using Ascenso.Becas.Infrastructure.Adapters.Observabilidad;
using Ascenso.Becas.Infrastructure.Adapters.Persistence;
using Ascenso.Becas.Infrastructure.Dependencias;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Ascenso.Becas.Infrastructure.Adapters.Trabajos;

/// <summary>Repara calendarios faltantes sin bloquear otras becas del lote.</summary>
public sealed class ReconciliarCalendariosInicialesJob
{
    private static readonly Action<ILogger, Guid, Exception?> _planPendiente =
        LoggerMessage.Define<Guid>(LogLevel.Warning,
            new EventId(1, nameof(ReconciliarCalendariosInicialesJob)),
            "Calendario de la beca {BecaId} pendiente por plan oficial.");
    private readonly BecasDbContext _contexto;
    private readonly ICommandDispatcher _despachador;
    private readonly IOptions<OpcionesTrabajosHangfire> _opciones;
    private readonly ILogger<ReconciliarCalendariosInicialesJob> _logger;

    public ReconciliarCalendariosInicialesJob(BecasDbContext contexto,
        ICommandDispatcher despachador,
        IOptions<OpcionesTrabajosHangfire> opciones,
        ILogger<ReconciliarCalendariosInicialesJob> logger)
    {
        _contexto = contexto ?? throw new ArgumentNullException(nameof(contexto));
        _despachador = despachador ?? throw new ArgumentNullException(nameof(despachador));
        _opciones = opciones ?? throw new ArgumentNullException(nameof(opciones));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    [Queue(RegistroHangfire.ColaCritica)]
    public Task Ejecutar(CancellationToken cancellationToken = default)
        => TelemetriaHangfire.EjecutarAsync(
            nameof(ReconciliarCalendariosInicialesJob),
            () => EjecutarAsync(cancellationToken));

    private async Task EjecutarAsync(CancellationToken cancellationToken)
    {
        Guid? ultimoId = null;
        while (true)
        {
            var consulta = _contexto.Becas.AsNoTracking()
                .Where(beca => beca.Estado == EstadoBeca.Activa
                    && !_contexto.CalendariosDesembolso.Any(calendario =>
                        calendario.BecaId == beca.Id
                        && calendario.PeriodoAcademicoId == beca.PeriodoVigenteActualId));
            if (ultimoId.HasValue)
                consulta = consulta.Where(beca => beca.Id.CompareTo(ultimoId.Value) > 0);
            var pendientes = await consulta.OrderBy(beca => beca.Id)
                .Take(_opciones.Value.LimiteCalendariosPorReconciliacion)
                .Select(beca => beca.Id)
                .ToArrayAsync(cancellationToken);
            if (pendientes.Length == 0)
                break;

            foreach (var becaId in pendientes)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    await _despachador.EnviarAsync<GenerarCalendarioInicialCommand, bool>(
                        new GenerarCalendarioInicialCommand(becaId), cancellationToken);
                }
                catch (ConfiguracionProgramaNoDisponibleException)
                {
                    MarcarPendiente(becaId);
                }
                catch (DependenciaNoDisponibleException)
                {
                    MarcarPendiente(becaId);
                }
                catch (HttpRequestException)
                {
                    MarcarPendiente(becaId);
                }
                catch (Exception excepcion) when (excepcion is not OperationCanceledException)
                {
                    MarcarPendiente(becaId, excepcion);
                }
            }

            ultimoId = pendientes[^1];
            if (pendientes.Length < _opciones.Value.LimiteCalendariosPorReconciliacion)
                break;
        }
    }

    private void MarcarPendiente(Guid becaId, Exception? excepcion = null)
    {
        _contexto.ChangeTracker.Clear();
        _planPendiente(_logger, becaId, excepcion);
    }
}
