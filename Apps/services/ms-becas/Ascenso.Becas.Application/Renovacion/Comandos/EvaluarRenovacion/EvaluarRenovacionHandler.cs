using Ascenso.Becas.Application.Comun;
using Ascenso.Becas.Application.Despacho;
using Ascenso.Becas.Application.Excepciones;
using Ascenso.Becas.Application.IntegracionEventos;
using Ascenso.Becas.Application.Otorgamiento;
using Ascenso.Becas.Application.Otorgamiento.Puertos;
using Ascenso.Becas.Application.Renovacion.Dtos;
using Ascenso.Becas.Application.Renovacion.Puertos;
using Ascenso.Becas.Application.Renovacion.Servicios;
using Ascenso.Becas.Domain.Comun;
using Ascenso.Becas.Domain.Desembolsos.Agregados;
using Ascenso.Becas.Domain.Desembolsos.Eventos;
using Ascenso.Becas.Domain.Enums;
using Ascenso.Becas.Domain.Otorgamiento.Datos;
using Ascenso.Becas.Domain.Otorgamiento.Eventos;
using Ascenso.Becas.Domain.Otorgamiento.Servicios;
using Ascenso.Becas.Domain.Ports;
using Ascenso.Becas.Domain.Renovacion.Agregados;
using Ascenso.Becas.Domain.Renovacion.Eventos;

namespace Ascenso.Becas.Application.Renovacion.Comandos.EvaluarRenovacion;

/// <summary>Decide la renovación y crea la sucesora en una transacción local.</summary>
public sealed class EvaluarRenovacionHandler
    : ICommandHandler<EvaluarRenovacionCommand, SolicitudRenovacionDto>
{
    private readonly ISolicitudRenovacionRepository _solicitudes;
    private readonly IBecaRepository _becas;
    private readonly IReporteAcademicoRepository _reportes;
    private readonly ICalendarioDesembolsoRepository _calendarios;
    private readonly IPlanNuevoPeriodoPrograma _planes;
    private readonly IPeriodoSiguienteRenovacionPrograma _siguientes;
    private readonly IVentanaRenovacionPrograma _ventanas;
    private readonly IProgramasClient _programas;
    private readonly IUnitOfWork _unidad;
    private readonly IContextoOperacionActual _contextoActual;
    private readonly IClock _reloj;
    private readonly IOutboxBeca _outbox;
    private readonly IIntencionAprobacionRenovacionStore _intenciones;
    private readonly IIntencionMovimientoFinancieroStore _movimientos;

    public EvaluarRenovacionHandler(ISolicitudRenovacionRepository solicitudes,
        IBecaRepository becas, IReporteAcademicoRepository reportes,
        ICalendarioDesembolsoRepository calendarios,
        IPlanNuevoPeriodoPrograma planes, IVentanaRenovacionPrograma ventanas,
        IPeriodoSiguienteRenovacionPrograma siguientes,
        IProgramasClient programas,
        IUnitOfWork unidad, IContextoOperacionActual contextoActual,
        IClock reloj, IOutboxBeca outbox,
        IIntencionAprobacionRenovacionStore intenciones,
        IIntencionMovimientoFinancieroStore movimientos)
    {
        _solicitudes = solicitudes ?? throw new ArgumentNullException(nameof(solicitudes));
        _becas = becas ?? throw new ArgumentNullException(nameof(becas));
        _reportes = reportes ?? throw new ArgumentNullException(nameof(reportes));
        _calendarios = calendarios ?? throw new ArgumentNullException(nameof(calendarios));
        _planes = planes ?? throw new ArgumentNullException(nameof(planes));
        _siguientes = siguientes ?? throw new ArgumentNullException(nameof(siguientes));
        _ventanas = ventanas ?? throw new ArgumentNullException(nameof(ventanas));
        _programas = programas ?? throw new ArgumentNullException(nameof(programas));
        _unidad = unidad ?? throw new ArgumentNullException(nameof(unidad));
        _contextoActual = contextoActual ?? throw new ArgumentNullException(nameof(contextoActual));
        _reloj = reloj ?? throw new ArgumentNullException(nameof(reloj));
        _outbox = outbox ?? throw new ArgumentNullException(nameof(outbox));
        _intenciones = intenciones ?? throw new ArgumentNullException(nameof(intenciones));
        _movimientos = movimientos ?? throw new ArgumentNullException(nameof(movimientos));
    }

    public async Task<SolicitudRenovacionDto> HandleAsync(
        EvaluarRenovacionCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command.SolicitudRenovacionId == Guid.Empty
            || string.IsNullOrWhiteSpace(command.MotivoDecision))
            throw new SolicitudInvalidaException(
                "La solicitud y el motivo de evaluación son obligatorios.");

        // La preparación debe terminar antes de abrir la transacción que borra
        // la intención: Serializable no ve filas insertadas después de su snapshot.
        if (command.Aprobar
            && await _intenciones.ObtenerAsync(command.SolicitudRenovacionId,
                cancellationToken) is null)
            await PrepararIntencionAsync(command, cancellationToken);
        if (command.Aprobar)
        {
            // Serializa reintentos del job y de la API. Solo se descarta un rechazo
            // concluyente de la creación, nunca un fallo tras recibir una reserva.
            await _unidad.EjecutarEnTransaccionAsync(async token =>
            {
                await _solicitudes.ObtenerParaActualizarAsync(command.SolicitudRenovacionId, token);
                var pendiente = await _intenciones.ObtenerAsync(command.SolicitudRenovacionId, token);
                if (pendiente is null)
                    return;
                if (pendiente.MotivoDecision != command.MotivoDecision.Trim())
                    throw new ConflictoOperacionException(
                        "La renovación tiene otra decisión pendiente de reconciliación.");
                await CoordinarReservaAsync(pendiente, token);
            }, cancellationToken);
        }

        SolicitudRenovacionDto? resultado = null;
        await _unidad.EjecutarEnTransaccionAsync(async token =>
            {
                var solicitud = await _solicitudes.ObtenerParaActualizarAsync(
                    command.SolicitudRenovacionId, token)
                    ?? throw new RecursoNoEncontradoException(
                        "solicitud de renovación", command.SolicitudRenovacionId);
                var intencion = await _intenciones.ObtenerAsync(solicitud.Id, token);
                if (solicitud.Estado == EstadoRenovacion.Aprobada
                    && command.Aprobar && intencion is null
                    && solicitud.MotivoDecision == command.MotivoDecision.Trim())
                {
                    resultado = SolicitudRenovacionDto.Desde(solicitud);
                    return;
                }
                if (solicitud.Estado != EstadoRenovacion.SolicitadaEnCurso)
                    throw new ConflictoOperacionException(
                        "La solicitud de renovación ya tiene una decisión.");
                var beca = await _becas.ObtenerBecaParaActualizarAsync(
                    solicitud.BecaId, token)
                    ?? throw new RecursoNoEncontradoException("beca", solicitud.BecaId);
                if (beca.Estado != EstadoBeca.Activa || !beca.TieneRenovacionEnCurso
                    || beca.PeriodoVigenteActualId != solicitud.PeriodoOrigenId)
                    throw new ConflictoOperacionException(
                        "La beca ya no admite esta decisión de renovación.");

                if (!command.Aprobar)
                {
                    if (intencion is not null)
                        throw new ConflictoOperacionException(
                            "La aprobación está pendiente de reconciliación y no admite rechazo.");
                    var contextoRechazo = ContextoAplicacion.Crear(_contextoActual,
                        _reloj, command.MotivoDecision);
                    if (solicitud.ReservaPresupuestoId is Guid reservaExistente)
                        await _programas.LiberarReservaAsync(beca.ProgramaBecaId,
                            reservaExistente, solicitud.Id, token);
                    solicitud.Rechazar(command.MotivoDecision, contextoRechazo);
                    beca.RechazarRenovacionEnCurso(contextoRechazo);
                    await _outbox.EncolarMensajeAsync(FabricaEventosAuditoria.CrearDecision(
                        "RENOVACION", "SolicitudRenovacion", solicitud.Id,
                        "SOLICITADA_EN_CURSO", "RECHAZADA", command.MotivoDecision,
                        beca.Id, beca.ProgramaBecaId, beca.PostulanteEstudianteId,
                        contextoRechazo, beca.Version, _contextoActual.RolAutor,
                        _contextoActual.NombreAutor, "COORDINADOR_PROGRAMA",
                        "Coordinador de becas"), token);
                    await _unidad.GuardarCambiosAsync(token);
                    resultado = SolicitudRenovacionDto.Desde(solicitud);
                    return;
                }
                if (intencion is null)
                    throw new InvalidOperationException(
                        "No existe la intención preparada de aprobación.");
                if (intencion.BecaId != beca.Id
                    || intencion.ProgramaBecaId != beca.ProgramaBecaId
                    || intencion.MotivoDecision != command.MotivoDecision.Trim())
                    throw new ConflictoOperacionException(
                        "La renovación tiene otra decisión pendiente de reconciliación.");

                var contexto = intencion.Contexto;
                var plan = intencion.Plan;
                ValidarPlan(solicitud, beca.ProgramaBecaId, plan);
                if (intencion.MontoSolicitado != solicitud.MontoSolicitado
                    || !intencion.ReservaActivada
                    || intencion.ReservaId is not Guid reservaId)
                    throw new ConflictoOperacionException(
                        "La reserva de renovación no está activada y confirmada.");
                var sucesora = beca.CrearSucesoraPorRenovacion(new DatosBecaSucesora(
                    solicitud.PeriodoSolicitadoId, plan!.CostoMatriculaReferenciaId,
                    solicitud.MontoSolicitado, reservaId, plan.Cobertura, plan.Condiciones,
                    plan.RequiereCompromisoFirmado, plan.RequiereNuevaFirma,
                    FolioBeca.Crear(intencion.BecaSucesoraId ?? solicitud.Id),
                    plan.UrlPlantillaCompromiso,
                    plan.NombrePrograma, plan.PermiteAcumulacion, intencion.BecaSucesoraId), contexto);
                var calendario = CalendarioDesembolso.Programar(sucesora.Id,
                    solicitud.PeriodoSolicitadoId, plan.Frecuencia, plan.Destinatario,
                    solicitud.MontoSolicitado, plan.FechaInicio, plan.FechaFin,
                    plan.Cuotas, contexto);
                await _becas.AdquirirBloqueoEstudianteAsync(
                    beca.PostulanteEstudianteId, token);
                var activas = await _becas.ObtenerActivasPorEstudianteAsync(
                    beca.PostulanteEstudianteId, token);
                PoliticaNoDobleBeneficio.Validar(sucesora,
                    activas.Where(item => item.Id != beca.Id));
                solicitud.ConfirmarReservaPresupuestaria(reservaId,
                    solicitud.MontoSolicitado, contexto);
                solicitud.Aprobar(command.MotivoDecision, contexto);
                beca.Renovar(contexto);
                await _becas.AgregarAsync(sucesora, token);
                await _calendarios.AgregarAsync(calendario, token);
                foreach (var evento in beca.EventosDominio)
                    await _outbox.EncolarAsync(evento, beca.Version, token);
                foreach (var evento in sucesora.EventosDominio)
                    await _outbox.EncolarAsync(evento, sucesora.Version, token);
                var historial = beca.EventosDominio.OfType<HistorialEstadoBecaRegistradoEvento>()
                    .Single(item => item.EstadoNuevo == "RENOVADA");
                await _outbox.EncolarMensajeAsync(FabricaEventosAuditoria.CrearDecision(
                    "RENOVACION", "Beca", beca.Id, historial.EstadoAnterior, historial.EstadoNuevo,
                    intencion.MotivoDecision, beca.Id, beca.ProgramaBecaId, beca.PostulanteEstudianteId,
                    contexto, beca.Version, intencion.RolAutor, intencion.NombreAutor,
                    "COORDINADOR_PROGRAMA", "Coordinador de becas", historial.EventId), token);
                await _outbox.EncolarAsync(new RenovacionBecaAprobadaEvento(
                    solicitud.Id, beca.Id, sucesora.Id, beca.CadenaBecaId,
                    solicitud.PeriodoOrigenId, solicitud.PeriodoSolicitadoId,
                    contexto.CorrelacionId, contexto.Fecha), solicitud.Version, token);
                await _outbox.EncolarAsync(new BecaActivadaNuevoPeriodoEvento(
                    sucesora.Id, beca.Id, beca.CadenaBecaId,
                    solicitud.PeriodoSolicitadoId, contexto.CorrelacionId,
                    contexto.Fecha), sucesora.Version, token);
                foreach (var cuota in calendario.Desembolsos)
                    await _outbox.EncolarAsync(new DesembolsoProgramadoEvento(
                        sucesora.Id, calendario.Id, cuota.Id,
                        contexto.CorrelacionId, contexto.Fecha),
                        calendario.Version, token);
                await _intenciones.EliminarEnTransaccionAsync(solicitud.Id, token);
                await _unidad.GuardarCambiosAsync(token);
                resultado = SolicitudRenovacionDto.Desde(solicitud);
            }, NivelAislamientoTransaccion.Serializable, cancellationToken);

        return resultado ?? throw new InvalidOperationException(
            "La evaluación de renovación no produjo un resultado.");
    }

    private async Task CoordinarReservaAsync(
        IntencionAprobacionRenovacion intencion,
        CancellationToken cancellationToken)
    {
        var reservaId = intencion.ReservaId;
        if (reservaId is null)
        {
            if (intencion.ReservaAnteriorId is null || intencion.SaldoAnterior is null)
                throw new ConflictoOperacionException(
                    "La aprobación anterior requiere conciliar su reserva antes de continuar.");
            ResultadoReservaPresupuesto reserva;
            try
            {
                reserva = await _programas.ReservarAsync(intencion.ProgramaBecaId,
                    new SolicitudReservaPresupuesto("RENOVACION", intencion.SolicitudId,
                        intencion.Plan.PeriodoAcademicoId, intencion.MontoSolicitado, 0,
                        intencion.BecaId, intencion.ReservaAnteriorId, intencion.SaldoAnterior,
                        intencion.BecaSucesoraId),
                    cancellationToken);
            }
            catch (ReservaPresupuestoRechazadaException error) when (error.Codigo is
                ReservaPresupuestoRechazadaException.CodigoSinCupoOPresupuesto or
                ReservaPresupuestoRechazadaException.CodigoConvenioVencido)
            {
                await _intenciones.DescartarReservaRechazadaAsync(intencion.SolicitudId, cancellationToken);
                throw;
            }
            if (reserva is null || reserva.ReservaId == Guid.Empty
                || reserva.Monto != intencion.MontoSolicitado || reserva.Cupos != 0
                || reserva.Estado is not ("PENDIENTE" or "CONFIRMADA")
                || reserva.ExpiraEn <= _reloj.UtcNow)
                throw new ConflictoOperacionException(
                    "MS-PRG no confirmó una reserva válida para la renovación.");
            await _intenciones.RegistrarReservaAsync(intencion.SolicitudId,
                reserva.ReservaId, cancellationToken);
            reservaId = reserva.ReservaId;
        }
        if (!intencion.ReservaConfirmada)
        {
            await _programas.ConfirmarReservaAsync(intencion.ProgramaBecaId,
                reservaId.Value, intencion.SolicitudId, cancellationToken);
            await _intenciones.RegistrarConfirmacionAsync(intencion.SolicitudId,
                cancellationToken);
        }
        if (!intencion.ReservaActivada)
        {
            await _programas.ActivarReservaAsync(intencion.ProgramaBecaId,
                reservaId.Value, intencion.SolicitudId, cancellationToken);
            await _intenciones.RegistrarActivacionAsync(intencion.SolicitudId,
                cancellationToken);
        }
    }

    private async Task PrepararIntencionAsync(EvaluarRenovacionCommand command,
        CancellationToken cancellationToken)
    {
        await _unidad.EjecutarEnTransaccionAsync(async token =>
        {
            var solicitud = await _solicitudes.ObtenerParaActualizarAsync(
                command.SolicitudRenovacionId, token)
                ?? throw new RecursoNoEncontradoException(
                    "solicitud de renovación", command.SolicitudRenovacionId);
            if (solicitud.Estado == EstadoRenovacion.Aprobada
                && solicitud.MotivoDecision == command.MotivoDecision.Trim())
                return;
            if (solicitud.Estado != EstadoRenovacion.SolicitadaEnCurso)
                throw new ConflictoOperacionException(
                    "La solicitud de renovación ya tiene una decisión.");
            var beca = await _becas.ObtenerBecaParaActualizarAsync(
                solicitud.BecaId, token)
                ?? throw new RecursoNoEncontradoException("beca", solicitud.BecaId);
            if (beca.Estado != EstadoBeca.Activa || !beca.TieneRenovacionEnCurso
                || beca.PeriodoVigenteActualId != solicitud.PeriodoOrigenId)
                throw new ConflictoOperacionException(
                    "La beca ya no admite esta decisión de renovación.");
            var ventana = await CalendarioRenovacion.ObtenerVentanaAsync(_siguientes,
                _ventanas, beca.ProgramaBecaId, solicitud.PeriodoOrigenId,
                solicitud.PeriodoSolicitadoId, token);
            var hoy = DateOnly.FromDateTime(_reloj.UtcNow.UtcDateTime);
            if (hoy < ventana.Inicio || hoy > ventana.Fin
                || hoy > solicitud.FechaLimiteVentanaRenovacion)
                throw new ConflictoOperacionException(
                    "La ventana oficial de renovación ya no admite la aprobación.");

            var plan = await _planes.ObtenerAsync(beca.ProgramaBecaId,
                solicitud.PeriodoSolicitadoId, token);
            ValidarPlan(solicitud, beca.ProgramaBecaId, plan);
            var reporte = await _reportes.ObtenerPorBecaYPeriodoParaConsultaAsync(
                beca.Id, solicitud.PeriodoOrigenId, token);
            if (reporte?.Estado != EstadoReporteAcademico.Aprobado
                || reporte.Evaluacion?.EstadoConfirmacion != EstadoConsecuencia.Confirmada
                || !reporte.Evaluacion.CumpleCondiciones)
                throw new ConflictoOperacionException(
                    "La evaluación académica vigente no habilita la renovación.");

            if (beca.EsUltimoPeriodo()
                || (await _movimientos.ObtenerPorBecaAsync(beca.Id, token)).Count != 0)
                throw new ConflictoOperacionException(
                    "La beca agotó su duración o tiene movimientos pendientes de conciliación.");
            var contexto = ContextoAplicacion.Crear(_contextoActual, _reloj,
                command.MotivoDecision);
            await _intenciones.GuardarAsync(new IntencionAprobacionRenovacion(
                solicitud.Id, beca.Id, beca.ProgramaBecaId,
                solicitud.MontoSolicitado, command.MotivoDecision.Trim(),
                plan!, contexto, RolAutor: _contextoActual.RolAutor,
                NombreAutor: _contextoActual.NombreAutor,
                ReservaAnteriorId: await ReservaVigente.ObtenerIdAsync(beca, _solicitudes, token),
                SaldoAnterior: beca.ObtenerSaldoReservaVigente(), BecaSucesoraId: UuidV7.Nuevo()), token);
        }, NivelAislamientoTransaccion.Serializable, cancellationToken);
    }

    private static void ValidarPlan(SolicitudRenovacion solicitud,
        Guid programaId, PlanNuevoPeriodo? plan)
    {
        if (plan is null || plan.ProgramaBecaId != programaId
            || plan.PeriodoAcademicoId != solicitud.PeriodoSolicitadoId
            || plan.CostoMatriculaReferenciaId == Guid.Empty
            || plan.MontoReferenciaMatricula <= 0m
            || string.IsNullOrWhiteSpace(plan.NombrePrograma)
            || plan.NombrePrograma.Trim().Length > 200
            || decimal.Round(plan.MontoReferenciaMatricula, 2)
                != plan.MontoReferenciaMatricula
            || plan.Cobertura is null || plan.Condiciones is null
            || plan.Cuotas is null || plan.Cuotas.Count == 0
            || plan.Cuotas.Sum(cuota => cuota.Monto) != solicitud.MontoSolicitado
            || solicitud.MontoSolicitado <= 0m)
            throw new ConflictoOperacionException(
                "Faltan datos oficiales válidos del nuevo periodo para aprobar la renovación.");
        if (CalculadoraMontoOferta.CalcularMontoPorPeriodo(plan.Cobertura,
                plan.MontoReferenciaMatricula) != solicitud.MontoSolicitado)
            throw new ConflictoOperacionException(
                "El monto solicitado no coincide con la cobertura y el costo del nuevo periodo.");
    }
}
