using Ascenso.Becas.Application.Comun;
using Ascenso.Becas.Application.Despacho;
using Ascenso.Becas.Application.Excepciones;
using Ascenso.Becas.Application.Otorgamiento;
using Ascenso.Becas.Application.Otorgamiento.Puertos;
using Ascenso.Becas.Application.Pausas.Puertos;
using Ascenso.Becas.Domain.Desembolsos.Agregados;
using Ascenso.Becas.Domain.Enums;
using Ascenso.Becas.Domain.Otorgamiento.Agregados;
using Ascenso.Becas.Domain.Pausas.Agregados;
using Ascenso.Becas.Domain.Ports;

namespace Ascenso.Becas.Application.Pausas.Comandos;

/// <summary>Coordina pausa, beca y cuotas bajo una transacción local.</summary>
public sealed class CasosUsoPausa :
    ICommandHandler<SolicitarPausaCommand, Guid>,
    ICommandHandler<EvaluarPausaCommand, Guid>,
    ICommandHandler<ReactivarPausaCommand, Guid>
{
    private const string RequisitosReactivacion =
        "Entregar un nuevo reporte académico aprobado y obtener una evaluación de permanencia favorable.";

    private readonly IPausaAplazamientoRepository _pausas;
    private readonly IBecaRepository _becas;
    private readonly ICalendarioDesembolsoRepository _calendarios;
    private readonly IReporteAcademicoRepository _reportes;
    private readonly IConfiguracionPausaPrograma _configuracion;
    private readonly IPeriodosAcademicosClient _periodos;
    private readonly IIntencionMovimientoFinancieroStore _intencionesFinancieras;
    private readonly IMovimientoPresupuestoPrograma _movimientos;
    private readonly IUnitOfWork _unidad;
    private readonly IContextoOperacionActual _contextoActual;
    private readonly IClock _reloj;
    private readonly IOutboxBeca _outbox;

    public CasosUsoPausa(IPausaAplazamientoRepository pausas,
        IBecaRepository becas, ICalendarioDesembolsoRepository calendarios,
        IReporteAcademicoRepository reportes,
        IConfiguracionPausaPrograma configuracion,
        IPeriodosAcademicosClient periodos,
        IIntencionMovimientoFinancieroStore intencionesFinancieras,
        IMovimientoPresupuestoPrograma movimientos, IUnitOfWork unidad,
        IContextoOperacionActual contextoActual, IClock reloj, IOutboxBeca outbox)
    {
        _pausas = pausas ?? throw new ArgumentNullException(nameof(pausas));
        _becas = becas ?? throw new ArgumentNullException(nameof(becas));
        _calendarios = calendarios ?? throw new ArgumentNullException(nameof(calendarios));
        _reportes = reportes ?? throw new ArgumentNullException(nameof(reportes));
        _configuracion = configuracion ?? throw new ArgumentNullException(nameof(configuracion));
        _periodos = periodos ?? throw new ArgumentNullException(nameof(periodos));
        _intencionesFinancieras = intencionesFinancieras
            ?? throw new ArgumentNullException(nameof(intencionesFinancieras));
        _movimientos = movimientos ?? throw new ArgumentNullException(nameof(movimientos));
        _unidad = unidad ?? throw new ArgumentNullException(nameof(unidad));
        _contextoActual = contextoActual ?? throw new ArgumentNullException(nameof(contextoActual));
        _reloj = reloj ?? throw new ArgumentNullException(nameof(reloj));
        _outbox = outbox ?? throw new ArgumentNullException(nameof(outbox));
    }

    public async Task<Guid> HandleAsync(SolicitarPausaCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(command.Datos);
        Guid pausaId = Guid.Empty;
        await _unidad.EjecutarEnTransaccionAsync(async token =>
        {
            var beca = await _becas.ObtenerBecaParaActualizarAsync(command.Datos.BecaId, token)
                ?? throw new RecursoNoEncontradoException("beca", command.Datos.BecaId);
            if (beca.Estado != EstadoBeca.Activa
                || await _pausas.ExisteAbiertaPorBecaAsync(beca.Id, token))
                throw new ConflictoOperacionException("La beca no admite otra solicitud de pausa.");
            await ValidarPeriodoActualAsync(beca.PeriodoVigenteActualId, token);
            var configuracion = await ObtenerConfiguracionAsync(beca.ProgramaBecaId,
                beca.PeriodoVigenteActualId, token);
            if (configuracion.DuracionMaximaPeriodos == 0)
                throw new ConflictoOperacionException(
                    "El programa no habilita pausas en este periodo.");
            if (command.Datos.DuracionPeriodosSolicitada <= 0
                || command.Datos.DuracionPeriodosSolicitada > configuracion.DuracionMaximaPeriodos)
                throw new SolicitudInvalidaException(
                    "La duración solicitada supera el máximo configurado por el programa.");
            var contexto = ContextoAplicacion.Crear(_contextoActual, _reloj);
            var pausa = PausaAplazamiento.Solicitar(
                command.Datos, configuracion.DuracionMaximaPeriodos, contexto);
            await _pausas.AgregarAsync(pausa, token);
            await EncolarEventosPausaAsync(pausa, token);
            await _unidad.GuardarCambiosAsync(token);
            pausaId = pausa.Id;
        }, NivelAislamientoTransaccion.Serializable, cancellationToken);
        return pausaId;
    }

    public async Task<Guid> HandleAsync(EvaluarPausaCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        Guid suspensionId = Guid.Empty;
        await _unidad.EjecutarEnTransaccionAsync(async token =>
        {
            var pausa = await _pausas.ObtenerParaActualizarAsync(command.PausaId, token)
                ?? throw new RecursoNoEncontradoException("pausa", command.PausaId);
            var beca = await ObtenerBecaAsync(pausa.BecaId, token);
            if (pausa.Estado != EstadoPausa.Solicitada || beca.Estado != EstadoBeca.Activa)
                throw new ConflictoOperacionException("La pausa o la beca ya no admiten evaluación.");
            if (!command.Aprobar)
            {
                var contextoRechazo = ContextoAplicacion.Crear(_contextoActual,
                    _reloj, command.JustificacionDictamen);
                pausa.IniciarRevision(contextoRechazo);
                pausa.Rechazar(command.JustificacionDictamen, contextoRechazo);
                await _unidad.GuardarCambiosAsync(token);
                return;
            }
            if (command.FechaRevisionObligatoria is null)
                throw new SolicitudInvalidaException("Falta la fecha obligatoria de revisión.");
            if (command.FechaRevisionObligatoria < pausa.FechaInicio
                || command.FechaRevisionObligatoria > pausa.FechaFinEstimada)
                throw new SolicitudInvalidaException(
                    "La fecha de revisión debe estar dentro del periodo de pausa solicitado.");
            var version = beca.Version;
            var movimiento = CrearMovimiento(beca, pausa.Id,
                TipoMovimientoPresupuestoPrograma.Suspension, version);
            // Una intención existente ya pasó la política oficial antes del primer intento remoto.
            // La reconciliación no debe depender de que esa política siga disponible o idéntica.
            if (await _intencionesFinancieras.ObtenerAsync(
                    movimiento.ClaveIdempotencia, token) is null)
            {
                var configuracion = await ObtenerConfiguracionAsync(beca.ProgramaBecaId,
                    beca.PeriodoVigenteActualId, token);
                if (configuracion.DuracionMaximaPeriodos == 0)
                    throw new ConflictoOperacionException(
                        "El programa no habilita pausas en este periodo.");
                if (pausa.DuracionPeriodosSolicitada > configuracion.DuracionMaximaPeriodos)
                    throw new ConflictoOperacionException(
                        "La duración supera la política vigente del programa.");
            }
            await _movimientos.AsegurarDisponibleAsync(token);
            var calendario = await ObtenerCalendarioActualAsync(beca, token);
            var intencion = await PrepararIntencionAsync(movimiento,
                command, null, command.JustificacionDictamen, token);
            var contexto = intencion.Contexto;
            pausa.IniciarRevision(contexto);
            pausa.Aprobar(command.JustificacionDictamen,
                RequisitosReactivacion,
                command.FechaRevisionObligatoria.Value, contexto);
            var suspension = beca.Suspender(TipoSuspensionBeca.PausaAplazamiento,
                pausa.Motivo, RequisitosReactivacion,
                pausa.FechaInicio, pausa.FechaRevisionObligatoria, false, contexto);
            pausa.VincularSuspension(suspension.Id, contexto);
            calendario?.SuspenderCuotasProgramadas(beca.Id, beca.Estado,
                suspension.Id, pausa.Id, contexto);
            await _intencionesFinancieras.GuardarAsync(intencion, token);
            await _movimientos.RegistrarAsync(movimiento, token);
            await EncolarEventosAsync(beca, calendario, token);
            await EncolarEventosPausaAsync(pausa, token);
            await _intencionesFinancieras.EliminarEnTransaccionAsync(
                movimiento.ClaveIdempotencia, token);
            await _unidad.GuardarCambiosAsync(token);
            suspensionId = suspension.Id;
        }, cancellationToken);
        return suspensionId;
    }

    public async Task<Guid> HandleAsync(ReactivarPausaCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        Guid suspensionId = Guid.Empty;
        await _unidad.EjecutarEnTransaccionAsync(async token =>
        {
            var pausa = await _pausas.ObtenerParaActualizarAsync(command.PausaId, token)
                ?? throw new RecursoNoEncontradoException("pausa", command.PausaId);
            var beca = await ObtenerBecaAsync(pausa.BecaId, token);
            if (pausa.Estado != EstadoPausa.AprobadaActiva
                || pausa.SuspensionDesembolsoId is not Guid idSuspension
                || beca.Estado != EstadoBeca.Suspendida)
                throw new ConflictoOperacionException("La beca no tiene esta pausa activa.");
            var reporte = await _reportes.ObtenerPorIdAsync(command.ReporteAcademicoId, token)
                ?? throw new RecursoNoEncontradoException(
                    "reporte académico", command.ReporteAcademicoId);
            if (reporte.BecaId != beca.Id
                || reporte.PeriodoAcademicoId != beca.PeriodoVigenteActualId
                || reporte.Estado != EstadoReporteAcademico.Aprobado
                || reporte.Evaluacion?.EstadoConfirmacion != EstadoConsecuencia.Confirmada
                || !reporte.Evaluacion.CumpleCondiciones
                || pausa.FechaAprobacion is null
                || reporte.FechaEntrega <= pausa.FechaAprobacion)
                throw new ConflictoOperacionException(
                    "La reactivación requiere un nuevo reporte aprobado y evaluación favorable de esta beca.");
            await _movimientos.AsegurarDisponibleAsync(token);
            var version = beca.Version;
            var calendario = await ObtenerCalendarioActualAsync(beca, token);
            var movimiento = CrearMovimiento(beca, pausa.Id,
                TipoMovimientoPresupuestoPrograma.Reanudacion, version);
            var intencion = await PrepararIntencionAsync(movimiento,
                null, command, command.Justificacion, token);
            var contexto = intencion.Contexto;
            pausa.Reactivar(reporte.Id, reporte.Evaluacion.Id, reporte.FechaEntrega,
                true, DateOnly.FromDateTime(contexto.Fecha.UtcDateTime), contexto);
            beca.ReactivarTrasPausa(idSuspension, reporte.Id, reporte.Evaluacion.Id,
                true, contexto);
            calendario?.ReanudarCuotasTrasPausa(beca.Id, beca.Estado,
                idSuspension, pausa.Id, true, contexto);
            await _intencionesFinancieras.GuardarAsync(intencion, token);
            await _movimientos.RegistrarAsync(movimiento, token);
            await EncolarEventosAsync(beca, calendario, token);
            await EncolarEventosPausaAsync(pausa, token);
            await _intencionesFinancieras.EliminarEnTransaccionAsync(
                movimiento.ClaveIdempotencia, token);
            await _unidad.GuardarCambiosAsync(token);
            suspensionId = idSuspension;
        }, cancellationToken);
        return suspensionId;
    }

    private async Task<Beca> ObtenerBecaAsync(Guid becaId, CancellationToken token)
        => await _becas.ObtenerBecaParaActualizarAsync(becaId, token)
            ?? throw new RecursoNoEncontradoException("beca", becaId);

    private async Task ValidarPeriodoActualAsync(Guid periodoBecaId,
        CancellationToken token)
    {
        ResultadoPeriodoAcademico? periodoActual;
        try
        {
            periodoActual = await _periodos.ObtenerActualAsync(token);
        }
        catch (Exception excepcion) when (
            !token.IsCancellationRequested
            && excepcion is HttpRequestException or TimeoutException or TaskCanceledException)
        {
            throw new DependenciaNoDisponibleException("MS-PLT", excepcion);
        }

        if (periodoActual is null
            || periodoActual.PeriodoAcademicoId == Guid.Empty
            || periodoActual.PeriodoAcademicoId != periodoBecaId
            || !periodoActual.EsActual
            || !ResultadoPeriodoAcademico.EsEstadoVigente(periodoActual.Estado))
        {
            throw new DependenciaNoDisponibleException("MS-PLT",
                new InvalidOperationException(
                    "El periodo actual no coincide con el periodo vigente de la beca."));
        }
    }

    private async Task<ConfiguracionPausaPrograma> ObtenerConfiguracionAsync(
        Guid programaId, Guid periodoId, CancellationToken token)
    {
        var configuracion = await _configuracion.ObtenerAsync(programaId, periodoId, token);
        if (configuracion is null || configuracion.DuracionMaximaPeriodos < 0)
            throw new ConfiguracionProgramaNoDisponibleException(programaId,
                "Falta la duración máxima oficial de pausa del programa.");
        return configuracion;
    }

    private Task<CalendarioDesembolso?> ObtenerCalendarioActualAsync(
        Beca beca, CancellationToken token)
        => _calendarios.ObtenerPorBecaYPeriodoAsync(
            beca.Id, beca.PeriodoVigenteActualId, token);

    private static MovimientoPresupuestoPrograma CrearMovimiento(Beca beca, Guid pausaId,
        TipoMovimientoPresupuestoPrograma tipo, int version)
        => new(
            beca.ProgramaBecaId, beca.Id, beca.PeriodoVigenteActualId,
            pausaId, tipo, beca.MontoComprometidoPeriodoActual,
            $"pausa-{tipo.ToString().ToLowerInvariant()}-{pausaId:N}-{version}");

    private async Task<IntencionMovimientoFinanciero> PrepararIntencionAsync(
        MovimientoPresupuestoPrograma movimiento,
        EvaluarPausaCommand? evaluacion, ReactivarPausaCommand? reactivacion,
        string justificacion, CancellationToken token)
    {
        if (await _intencionesFinancieras.TieneRevocacionAcademicaPendienteAsync(movimiento.BecaId, token))
            throw new ConflictoOperacionException("La beca tiene una revocación académica pendiente.");
        var existente = await _intencionesFinancieras.ObtenerAsync(
            movimiento.ClaveIdempotencia, token);
        if (existente is not null)
        {
            if (existente.Movimiento != movimiento
                || existente.EvaluacionPausa != evaluacion
                || existente.ReactivacionPausa != reactivacion)
                throw new ConflictoOperacionException(
                    "Existe una operación financiera pendiente distinta para esta pausa.");
            return existente;
        }
        return new IntencionMovimientoFinanciero(movimiento, null, null,
            ContextoAplicacion.Crear(_contextoActual, _reloj, justificacion),
            evaluacion, reactivacion);
    }

    private async Task EncolarEventosAsync(Beca beca,
        CalendarioDesembolso? calendario, CancellationToken token)
    {
        foreach (var evento in beca.EventosDominio)
            await _outbox.EncolarAsync(evento, beca.Version, token);
        if (calendario is not null)
            foreach (var evento in calendario.EventosDominio)
                await _outbox.EncolarAsync(evento, calendario.Version, token);
    }

    private async Task EncolarEventosPausaAsync(PausaAplazamiento pausa,
        CancellationToken token)
    {
        foreach (var evento in pausa.EventosDominio)
            await _outbox.EncolarAsync(evento, pausa.Version, token);
    }
}
