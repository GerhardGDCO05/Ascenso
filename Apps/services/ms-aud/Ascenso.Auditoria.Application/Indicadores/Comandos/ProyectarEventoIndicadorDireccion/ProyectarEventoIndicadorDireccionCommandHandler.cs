using Ascenso.Auditoria.Application.Historial.Puertos;
using Ascenso.Auditoria.Application.Indicadores.Puertos;
using Ascenso.Auditoria.Domain.Excepciones;
using Ascenso.Auditoria.Domain.Indicadores.Agregados;
using Ascenso.Auditoria.Domain.Indicadores.Entidades;
using Ascenso.Auditoria.Domain.Interfaces;
using Ascenso.Auditoria.Domain.Reportes.Enums;

namespace Ascenso.Auditoria.Application.Indicadores.Comandos.ProyectarEventoIndicadorDireccion;

/// <summary>
/// Orquesta la proyección idempotente (<c>C8</c>) de eventos hacia los read models de
/// indicadores de Dirección (RF-40 / HU 40.1) y difunde notificaciones ligeras
/// exclusivamente después de confirmar la transacción cuando existan cambios reales.
/// </summary>
public sealed class ProyectarEventoIndicadorDireccionCommandHandler
{
    private const string TipoEntidadBeca = "BECA";

    private readonly IIndicadoresDireccionRepository _repositorio;
    private readonly IContextoBecaHistorial _contextoBecaHistorial;
    private readonly IUnitOfWork _unitOfWork;
    private readonly INotificadorIndicadoresDireccion _notificador;
    private readonly TimeProvider _timeProvider;

    public ProyectarEventoIndicadorDireccionCommandHandler(
        IIndicadoresDireccionRepository repositorio,
        IContextoBecaHistorial contextoBecaHistorial,
        IUnitOfWork unitOfWork,
        INotificadorIndicadoresDireccion notificador,
        TimeProvider timeProvider)
    {
        _repositorio = repositorio ?? throw new ArgumentNullException(nameof(repositorio));
        _contextoBecaHistorial = contextoBecaHistorial ?? throw new ArgumentNullException(nameof(contextoBecaHistorial));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _notificador = notificador ?? throw new ArgumentNullException(nameof(notificador));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    /// <returns><c>true</c> si el evento se proyectó por primera vez; <c>false</c> si ya había sido procesado.</returns>
    public async Task<bool> HandleAsync(
        ProyectarEventoIndicadorDireccionCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var tipoEvento = ValidarYResolverTipoEvento(command);
        var ahora = _timeProvider.GetUtcNow().ToUniversalTime();
        var eventoInbox = EventoProcesadoIndicador.Crear(command.EventoOrigenId, tipoEvento, ahora);

        var procesado = false;
        IndicadorDireccionActualizadoNotificacion? notificacionPendiente = null;

        await _unitOfWork.EjecutarEnTransaccionAsync(
            async token =>
            {
                if (!await _repositorio.IntentarRegistrarEventoProcesadoAsync(eventoInbox, token))
                {
                    return;
                }

                procesado = true;
                notificacionPendiente = command switch
                {
                    ProyectarHechoReportableIndicadorCommand hecho =>
                        await ProcesarHechoReportableAsync(hecho, tipoEvento, ahora, token),
                    ProyectarHechoHistorialBecaIndicadorCommand historial =>
                        await ProcesarHechoHistorialAsync(historial, tipoEvento, ahora, token),
                    ProyectarReporteAcademicoIndicadorCommand reporte =>
                        await ProcesarReporteAcademicoAsync(reporte, tipoEvento, ahora, token),
                    ProyectarEvaluacionPermanenciaIndicadorCommand evaluacion =>
                        await ProcesarEvaluacionPermanenciaAsync(evaluacion, tipoEvento, ahora, token),
                    ProyectarConsecuenciaPermanenciaIndicadorCommand consecuencia =>
                        await ProcesarConsecuenciaPermanenciaAsync(consecuencia, tipoEvento, ahora, token),
                    _ => throw new IndicadorDireccionInvalidoException("command", "tipo de comando no soportado"),
                };
            },
            cancellationToken);

        if (notificacionPendiente is not null)
        {
            await DifundirBestEffortAsync(notificacionPendiente, cancellationToken);
        }

        return procesado;
    }

    private async Task<IndicadorDireccionActualizadoNotificacion?> ProcesarHechoReportableAsync(
        ProyectarHechoReportableIndicadorCommand comando,
        string tipoEvento,
        DateTimeOffset ahora,
        CancellationToken token)
    {
        // Eventos exclusivos de HU-33A (impacto donantes): se registran en inbox sin alterar KPIs de RF-40.
        if (comando.TipoHecho is TipoHechoReporte.FondoDonanteAsignado or TipoHechoReporte.ResultadoAcademicoRegistrado)
        {
            return null;
        }

        await _repositorio.AdquirirBloqueoIndicadorAsync(comando.ProgramaBecaId, comando.PeriodoAcademicoId, token);

        switch (comando.TipoHecho)
        {
            case TipoHechoReporte.PostulacionRecibida:
                return await ProcesarPostulacionRecibidaAsync(comando, tipoEvento, ahora, token);

            case TipoHechoReporte.BecaActivada:
                return await ProcesarBecaActivadaReportableAsync(comando, tipoEvento, ahora, token);

            case TipoHechoReporte.BecaFinalizada:
                return await ProcesarBecaFinalizadaReportableAsync(comando, tipoEvento, ahora, token);

            case TipoHechoReporte.PresupuestoAsignado:
            case TipoHechoReporte.DesembolsoConfirmado:
            case TipoHechoReporte.DesembolsoRevertido:
                return await ProcesarMovimientoPresupuestarioAsync(comando, tipoEvento, ahora, token);

            default:
                return null;
        }
    }

    private async Task<IndicadorDireccionActualizadoNotificacion?> ProcesarPostulacionRecibidaAsync(
        ProyectarHechoReportableIndicadorCommand comando,
        string tipoEvento,
        DateTimeOffset ahora,
        CancellationToken token)
    {
        var clave = EstadoPostulacionIndicador.ResolverClavePostulacion(
            comando.AggregateId,
            comando.ProgramaBecaId,
            comando.PeriodoAcademicoId,
            comando.PostulanteEstudianteId!.Value);

        var existente = await _repositorio.ObtenerEstadoPostulacionAsync(clave, token);
        if (existente is not null)
        {
            return null;
        }

        var postulacion = EstadoPostulacionIndicador.RegistrarRecibida(
            clave,
            comando.ProgramaBecaId,
            comando.PeriodoAcademicoId,
            comando.PostulanteEstudianteId.Value,
            comando.FechaEventoUtc);
        await _repositorio.AgregarEstadoPostulacionAsync(postulacion, token);

        var indicador = await ObtenerOCrearIndicadorAsync(
            comando.ProgramaBecaId,
            comando.PeriodoAcademicoId,
            comando.FechaEventoUtc,
            ahora,
            token);
        indicador.RegistrarPostulacionRecibida(comando.FechaEventoUtc, ahora);

        return CrearNotificacion(indicador, tipoEvento);
    }

    private async Task<IndicadorDireccionActualizadoNotificacion?> ProcesarBecaActivadaReportableAsync(
        ProyectarHechoReportableIndicadorCommand comando,
        string tipoEvento,
        DateTimeOffset ahora,
        CancellationToken token)
    {
        var estadoBeca = await _repositorio.ObtenerEstadoBecaAsync(comando.BecaId!.Value, token);
        if (estadoBeca is null)
        {
            estadoBeca = EstadoBecaIndicador.CrearInicial(
                comando.BecaId.Value,
                comando.ProgramaBecaId,
                comando.PeriodoAcademicoId,
                comando.PostulanteEstudianteId,
                EstadoBecaIndicador.EstadoOtorgada,
                fueActivada: false,
                fechaUltimoEstadoBecaUtc: null);
            await _repositorio.AgregarEstadoBecaAsync(estadoBeca, token);
        }

        var resultado = estadoBeca.AplicarActivacion(comando.PostulanteEstudianteId, comando.FechaEventoUtc);
        if (!resultado.HuboCambioIndicador)
        {
            return null;
        }

        var indicador = await ObtenerOCrearIndicadorAsync(
            estadoBeca.ProgramaBecaId,
            estadoBeca.PeriodoAcademicoId,
            comando.FechaEventoUtc,
            ahora,
            token);
        indicador.RegistrarBecaActivada(comando.FechaEventoUtc, ahora);

        return CrearNotificacion(indicador, tipoEvento);
    }

    private async Task<IndicadorDireccionActualizadoNotificacion?> ProcesarBecaFinalizadaReportableAsync(
        ProyectarHechoReportableIndicadorCommand comando,
        string tipoEvento,
        DateTimeOffset ahora,
        CancellationToken token)
    {
        var estadoBeca = await _repositorio.ObtenerEstadoBecaAsync(comando.BecaId!.Value, token);
        if (estadoBeca is null)
        {
            estadoBeca = EstadoBecaIndicador.CrearInicial(
                comando.BecaId.Value,
                comando.ProgramaBecaId,
                comando.PeriodoAcademicoId,
                comando.PostulanteEstudianteId,
                EstadoBecaIndicador.EstadoBecaFinalizada,
                fueActivada: false,
                fechaUltimoEstadoBecaUtc: comando.FechaEventoUtc);
            await _repositorio.AgregarEstadoBecaAsync(estadoBeca, token);
            return null;
        }

        var resultado = estadoBeca.AplicarFinalizacionReportable(comando.FechaEventoUtc);
        if (!resultado.HuboCambioIndicador)
        {
            return null;
        }

        var indicador = await ObtenerOCrearIndicadorAsync(
            estadoBeca.ProgramaBecaId,
            estadoBeca.PeriodoAcademicoId,
            comando.FechaEventoUtc,
            ahora,
            token);
        indicador.AplicarDeltaBecariosEnRiesgo(resultado.DeltaBecariosEnRiesgo, comando.FechaEventoUtc, ahora);

        return CrearNotificacion(indicador, tipoEvento);
    }

    private async Task<IndicadorDireccionActualizadoNotificacion> ProcesarMovimientoPresupuestarioAsync(
        ProyectarHechoReportableIndicadorCommand comando,
        string tipoEvento,
        DateTimeOffset ahora,
        CancellationToken token)
    {
        var moneda = IndicadorDireccionPresupuesto.NormalizarMoneda(comando.Moneda);
        var monto = comando.Monto!.Value;

        var indicador = await ObtenerOCrearIndicadorAsync(
            comando.ProgramaBecaId,
            comando.PeriodoAcademicoId,
            comando.FechaEventoUtc,
            ahora,
            token);

        var presupuesto = await _repositorio.ObtenerPresupuestoAsync(
            comando.ProgramaBecaId,
            comando.PeriodoAcademicoId,
            moneda,
            token);

        if (presupuesto is null)
        {
            presupuesto = IndicadorDireccionPresupuesto.Crear(
                indicador.Id,
                comando.ProgramaBecaId,
                comando.PeriodoAcademicoId,
                moneda,
                comando.FechaEventoUtc,
                ahora);
            await _repositorio.AgregarPresupuestoAsync(presupuesto, token);
        }

        switch (comando.TipoHecho)
        {
            case TipoHechoReporte.PresupuestoAsignado:
                presupuesto.RegistrarPresupuestoAsignado(monto, comando.FechaEventoUtc, ahora);
                break;

            case TipoHechoReporte.DesembolsoConfirmado:
                presupuesto.RegistrarDesembolsoConfirmado(monto, comando.FechaEventoUtc, ahora);
                break;

            case TipoHechoReporte.DesembolsoRevertido:
                presupuesto.RegistrarDesembolsoRevertido(monto, comando.FechaEventoUtc, ahora);
                break;
        }

        indicador.RegistrarActualizacionFinanciera(comando.FechaEventoUtc, ahora);
        return CrearNotificacion(indicador, tipoEvento);
    }

    private async Task<IndicadorDireccionActualizadoNotificacion?> ProcesarHechoHistorialAsync(
        ProyectarHechoHistorialBecaIndicadorCommand comando,
        string tipoEvento,
        DateTimeOffset ahora,
        CancellationToken token)
    {
        // Hitos que no son de tipoEntidad BECA no cambian el estado vigente ni alteran indicadores.
        if (!string.Equals(comando.TipoEntidad.Trim(), TipoEntidadBeca, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        await _repositorio.AdquirirBloqueoIndicadorAsync(comando.ProgramaBecaId, comando.PeriodoAcademicoId, token);

        var estadoBeca = await _repositorio.ObtenerEstadoBecaAsync(comando.BecaId, token);
        if (estadoBeca is null)
        {
            estadoBeca = EstadoBecaIndicador.CrearInicial(
                comando.BecaId,
                comando.ProgramaBecaId,
                comando.PeriodoAcademicoId,
                comando.PostulanteEstudianteId,
                EstadoBecaIndicador.EstadoOtorgada,
                fueActivada: false,
                fechaUltimoEstadoBecaUtc: null);
            await _repositorio.AgregarEstadoBecaAsync(estadoBeca, token);
        }

        var resultado = estadoBeca.AplicarCambioEstadoHistorial(
            comando.EstadoNuevo,
            comando.PostulanteEstudianteId,
            comando.FechaEventoUtc);

        if (!resultado.HuboCambioIndicador)
        {
            return null;
        }

        var indicador = await ObtenerOCrearIndicadorAsync(
            estadoBeca.ProgramaBecaId,
            estadoBeca.PeriodoAcademicoId,
            comando.FechaEventoUtc,
            ahora,
            token);

        if (resultado.DeltaBecasActivadas > 0)
        {
            indicador.RegistrarBecaActivada(comando.FechaEventoUtc, ahora);
        }

        if (resultado.DeltaBecariosEnRiesgo != 0)
        {
            indicador.AplicarDeltaBecariosEnRiesgo(resultado.DeltaBecariosEnRiesgo, comando.FechaEventoUtc, ahora);
        }

        return CrearNotificacion(indicador, tipoEvento);
    }

    private async Task<IndicadorDireccionActualizadoNotificacion?> ProcesarReporteAcademicoAsync(
        ProyectarReporteAcademicoIndicadorCommand comando,
        string tipoEvento,
        DateTimeOffset ahora,
        CancellationToken token)
    {
        if (!comando.EntregaTardia)
        {
            return null;
        }

        var estadoBeca = await ResolverEstadoBecaConRespaldoAsync(
            comando.BecaId,
            comando.PeriodoAcademicoId,
            token);

        var resultado = estadoBeca.RegistrarSenialRiesgo(
            EstadoBecaIndicador.MotivoEntregaTardia,
            comando.FechaEventoUtc);

        return await AplicarResultadoRiesgoAsync(estadoBeca, resultado, comando.FechaEventoUtc, ahora, tipoEvento, token);
    }

    private async Task<IndicadorDireccionActualizadoNotificacion?> ProcesarEvaluacionPermanenciaAsync(
        ProyectarEvaluacionPermanenciaIndicadorCommand comando,
        string tipoEvento,
        DateTimeOffset ahora,
        CancellationToken token)
    {
        var estadoBeca = await ResolverEstadoBecaConRespaldoAsync(
            comando.BecaId,
            periodoAlternativo: null,
            token);

        var resultado = comando.CumpleCondiciones
            ? estadoBeca.RegistrarEvaluacionFavorable(comando.FechaEventoUtc)
            : estadoBeca.RegistrarSenialRiesgo(EstadoBecaIndicador.MotivoNoCumpleCondiciones, comando.FechaEventoUtc);

        return await AplicarResultadoRiesgoAsync(estadoBeca, resultado, comando.FechaEventoUtc, ahora, tipoEvento, token);
    }

    private async Task<IndicadorDireccionActualizadoNotificacion?> ProcesarConsecuenciaPermanenciaAsync(
        ProyectarConsecuenciaPermanenciaIndicadorCommand comando,
        string tipoEvento,
        DateTimeOffset ahora,
        CancellationToken token)
    {
        var estadoBeca = await ResolverEstadoBecaConRespaldoAsync(
            comando.BecaId,
            periodoAlternativo: null,
            token);

        var resultado = estadoBeca.RegistrarSenialRiesgo(
            EstadoBecaIndicador.MotivoConsecuencia(comando.ConsecuenciaAplicada),
            comando.FechaEventoUtc);

        return await AplicarResultadoRiesgoAsync(estadoBeca, resultado, comando.FechaEventoUtc, ahora, tipoEvento, token);
    }

    private async Task<EstadoBecaIndicador> ResolverEstadoBecaConRespaldoAsync(
        Guid becaId,
        Guid? periodoAlternativo,
        CancellationToken token)
    {
        var estadoBeca = await _repositorio.ObtenerEstadoBecaAsync(becaId, token);
        if (estadoBeca is not null)
        {
            await _repositorio.AdquirirBloqueoIndicadorAsync(estadoBeca.ProgramaBecaId, estadoBeca.PeriodoAcademicoId, token);
            return await _repositorio.ObtenerEstadoBecaAsync(becaId, token) ?? estadoBeca;
        }

        var contextoHistorial = await _contextoBecaHistorial.ObtenerAsync(becaId, token)
            ?? throw new ContextoBecaNoDisponibleException(becaId);

        var periodo = periodoAlternativo is { } p && p != Guid.Empty
            ? p
            : contextoHistorial.PeriodoAcademicoId;

        await _repositorio.AdquirirBloqueoIndicadorAsync(contextoHistorial.ProgramaBecaId, periodo, token);

        var existenteTrasBloqueo = await _repositorio.ObtenerEstadoBecaAsync(becaId, token);
        if (existenteTrasBloqueo is not null)
        {
            return existenteTrasBloqueo;
        }

        var materializado = EstadoBecaIndicador.CrearDesdeContextoHistorial(
            becaId,
            contextoHistorial.ProgramaBecaId,
            periodo,
            contextoHistorial.PostulanteEstudianteId);
        await _repositorio.AgregarEstadoBecaAsync(materializado, token);
        return materializado;
    }

    private async Task<IndicadorDireccionActualizadoNotificacion?> AplicarResultadoRiesgoAsync(
        EstadoBecaIndicador estadoBeca,
        ResultadoCambioEstadoBeca resultado,
        DateTimeOffset fechaEventoUtc,
        DateTimeOffset ahora,
        string tipoEvento,
        CancellationToken token)
    {
        if (!resultado.HuboCambioIndicador || resultado.DeltaBecariosEnRiesgo == 0)
        {
            return null;
        }

        var indicador = await ObtenerOCrearIndicadorAsync(
            estadoBeca.ProgramaBecaId,
            estadoBeca.PeriodoAcademicoId,
            fechaEventoUtc,
            ahora,
            token);
        indicador.AplicarDeltaBecariosEnRiesgo(resultado.DeltaBecariosEnRiesgo, fechaEventoUtc, ahora);

        return CrearNotificacion(indicador, tipoEvento);
    }

    private async Task<IndicadorDireccion> ObtenerOCrearIndicadorAsync(
        Guid programaBecaId,
        Guid periodoAcademicoId,
        DateTimeOffset fechaEventoUtc,
        DateTimeOffset ahora,
        CancellationToken token)
    {
        var indicador = await _repositorio.ObtenerIndicadorAsync(programaBecaId, periodoAcademicoId, token);
        if (indicador is not null)
        {
            return indicador;
        }

        indicador = IndicadorDireccion.Crear(programaBecaId, periodoAcademicoId, fechaEventoUtc, ahora);
        await _repositorio.AgregarIndicadorAsync(indicador, token);
        return indicador;
    }

    private async Task DifundirBestEffortAsync(
        IndicadorDireccionActualizadoNotificacion notificacion,
        CancellationToken cancellationToken)
    {
        try
        {
            await _notificador.NotificarActualizacionAsync(notificacion, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
#pragma warning disable CA1031 // La difusión en tiempo real es best-effort y nunca debe fallar ni reintentar un evento ya confirmado.
        catch (Exception)
#pragma warning restore CA1031
        {
            // El adaptador SignalR registra la advertencia; aquí garantizamos que el consumo nunca falle post-commit.
        }
    }

    private static IndicadorDireccionActualizadoNotificacion CrearNotificacion(
        IndicadorDireccion indicador,
        string tipoEvento)
        => new(
            indicador.ProgramaBecaId,
            indicador.PeriodoAcademicoId,
            indicador.UltimaActualizacionTiempoReal,
            tipoEvento);

    private static string ValidarYResolverTipoEvento(ProyectarEventoIndicadorDireccionCommand command)
    {
        Exigir(command.EventoOrigenId != Guid.Empty, "eventId", "es obligatorio");
        Exigir(command.FechaEventoUtc != default, "occurredAt", "es obligatorio");

        switch (command)
        {
            case ProyectarHechoReportableIndicadorCommand hecho:
                Exigir(hecho.ProgramaBecaId != Guid.Empty, "programaBecaId", "es obligatorio");
                Exigir(hecho.PeriodoAcademicoId != Guid.Empty, "periodoAcademicoId", "es obligatorio");
                if (hecho.TipoHecho == TipoHechoReporte.PostulacionRecibida)
                {
                    Exigir(hecho.PostulanteEstudianteId is { } p && p != Guid.Empty, "postulanteEstudianteId", "es obligatorio para POSTULACION_RECIBIDA");
                }
                else if (hecho.TipoHecho is TipoHechoReporte.BecaActivada or TipoHechoReporte.BecaFinalizada)
                {
                    Exigir(hecho.BecaId is { } b && b != Guid.Empty, "becaId", "es obligatorio para hechos de beca");
                }
                else if (hecho.TipoHecho is TipoHechoReporte.PresupuestoAsignado
                    or TipoHechoReporte.DesembolsoConfirmado
                    or TipoHechoReporte.DesembolsoRevertido)
                {
                    Exigir(hecho.Monto is > 0m, "monto", "debe ser mayor que cero");
                    _ = IndicadorDireccionPresupuesto.NormalizarMoneda(hecho.Moneda);
                }

                return hecho.TipoHecho.ACodigo();

            case ProyectarHechoHistorialBecaIndicadorCommand historial:
                Exigir(historial.BecaId != Guid.Empty, "becaId", "es obligatorio");
                Exigir(historial.ProgramaBecaId != Guid.Empty, "programaBecaId", "es obligatorio");
                Exigir(historial.PeriodoAcademicoId != Guid.Empty, "periodoAcademicoId", "es obligatorio");
                Exigir(!string.IsNullOrWhiteSpace(historial.TipoEntidad), "tipoEntidad", "es obligatorio");
                Exigir(!string.IsNullOrWhiteSpace(historial.EstadoNuevo), "estadoNuevo", "es obligatorio");
                var tipoEntidad = historial.TipoEntidad.Trim().ToUpperInvariant();
                var estado = historial.EstadoNuevo.Trim().ToUpperInvariant();
                return tipoEntidad == TipoEntidadBeca
                    ? $"HISTORIAL_BECA_{estado}"
                    : $"HISTORIAL_{tipoEntidad}_{estado}";

            case ProyectarReporteAcademicoIndicadorCommand reporte:
                Exigir(reporte.BecaId != Guid.Empty, "becaId", "es obligatorio");
                return reporte.EntregaTardia ? "REPORTE_ACADEMICO_TARDIO" : "REPORTE_ACADEMICO_EN_PLAZO";

            case ProyectarEvaluacionPermanenciaIndicadorCommand evaluacion:
                Exigir(evaluacion.BecaId != Guid.Empty, "becaId", "es obligatorio");
                return evaluacion.CumpleCondiciones ? "EVALUACION_PERMANENCIA_CUMPLE" : "EVALUACION_PERMANENCIA_NO_CUMPLE";

            case ProyectarConsecuenciaPermanenciaIndicadorCommand consecuencia:
                Exigir(consecuencia.BecaId != Guid.Empty, "becaId", "es obligatorio");
                Exigir(!string.IsNullOrWhiteSpace(consecuencia.ConsecuenciaAplicada), "consecuenciaAplicada", "es obligatorio");
                return "CONSECUENCIA_PERMANENCIA_APLICADA";

            default:
                throw new IndicadorDireccionInvalidoException("command", "tipo de comando no soportado");
        }
    }

    private static void Exigir(bool condicion, string campo, string motivo)
    {
        if (!condicion)
        {
            throw new IndicadorDireccionInvalidoException(campo, motivo);
        }
    }
}
