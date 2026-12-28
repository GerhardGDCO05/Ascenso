using System.Security.Cryptography;
using System.Text;
using Ascenso.Becas.Application.Comun;
using Ascenso.Becas.Application.Despacho;
using Ascenso.Becas.Application.Excepciones;
using Ascenso.Becas.Application.IntegracionEventos;
using Ascenso.Becas.Application.Otorgamiento;
using Ascenso.Becas.Application.Otorgamiento.Puertos;
using Ascenso.Becas.Application.SeguimientoAcademico.Dtos;
using Ascenso.Becas.Application.SeguimientoAcademico.Puertos;
using Ascenso.Becas.Domain.Desembolsos.Agregados;
using Ascenso.Becas.Domain.Enums;
using Ascenso.Becas.Domain.Otorgamiento.Agregados;
using Ascenso.Becas.Domain.Otorgamiento.Eventos;
using Ascenso.Becas.Domain.Ports;
using Ascenso.Becas.Domain.SeguimientoAcademico.Eventos;
using Ascenso.Becas.Domain.Servicios;
using Ascenso.Becas.Domain.Transiciones;

namespace Ascenso.Becas.Application.SeguimientoAcademico.Comandos.AplicarConsecuenciaPermanencia;

/// <summary>
/// Aplica la consecuencia académica confirmada y su transición financiera.
/// </summary>
public sealed class AplicarConsecuenciaPermanenciaHandler
    : ICommandHandler<AplicarConsecuenciaPermanenciaCommand, EvaluacionPermanenciaDto>
{
    private readonly IReporteAcademicoRepository _reportes;
    private readonly IBecaRepository _becas;
    private readonly ICalendarioDesembolsoRepository _calendarios;
    private readonly IMovimientoPresupuestoPrograma _movimientos;
    private readonly IOtpClient _otp;
    private readonly IIntentoRevocacionAcademicaStore _intentosRevocacion;
    private readonly IIntencionMovimientoFinancieroStore _intenciones;
    private readonly IUnitOfWork _unidadDeTrabajo;
    private readonly IContextoOperacionActual _contextoActual;
    private readonly IClock _reloj;
    private readonly IOutboxBeca _outbox;

    public AplicarConsecuenciaPermanenciaHandler(
        IReporteAcademicoRepository reportes, IUnitOfWork unidadDeTrabajo,
        IContextoOperacionActual contextoActual, IClock reloj,
        IOutboxBeca outbox, IBecaRepository becas,
        ICalendarioDesembolsoRepository calendarios,
        IMovimientoPresupuestoPrograma movimientos,
        IIntencionMovimientoFinancieroStore intenciones, IOtpClient otp,
        IIntentoRevocacionAcademicaStore intentosRevocacion)
    {
        _reportes = reportes ?? throw new ArgumentNullException(nameof(reportes));
        _becas = becas ?? throw new ArgumentNullException(nameof(becas));
        _calendarios = calendarios ?? throw new ArgumentNullException(nameof(calendarios));
        _movimientos = movimientos ?? throw new ArgumentNullException(nameof(movimientos));
        _otp = otp ?? throw new ArgumentNullException(nameof(otp));
        _intentosRevocacion = intentosRevocacion
            ?? throw new ArgumentNullException(nameof(intentosRevocacion));
        _intenciones = intenciones ?? throw new ArgumentNullException(nameof(intenciones));
        _unidadDeTrabajo = unidadDeTrabajo ?? throw new ArgumentNullException(nameof(unidadDeTrabajo));
        _contextoActual = contextoActual ?? throw new ArgumentNullException(nameof(contextoActual));
        _reloj = reloj ?? throw new ArgumentNullException(nameof(reloj));
        _outbox = outbox ?? throw new ArgumentNullException(nameof(outbox));
    }

    public async Task<EvaluacionPermanenciaDto> HandleAsync(
        AplicarConsecuenciaPermanenciaCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        EvaluacionPermanenciaDto? resultado = null;
        Guid? autorizacionIntentada = null;
        try
        {
            await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async token =>
            {
                var reporte = await _reportes.ObtenerPorIdAsync(command.ReporteAcademicoId, token)
                    ?? throw new RecursoNoEncontradoException(
                        "reporte académico", command.ReporteAcademicoId);
                if (reporte.Evaluacion?.EstadoConfirmacion != EstadoConsecuencia.Confirmada)
                    throw new ConflictoOperacionException(
                        "La consecuencia requiere confirmación del coordinador.");
                if (reporte.Evaluacion.ConsecuenciaAplicada is not null)
                    throw new ConflictoOperacionException(
                        "La consecuencia académica ya fue aplicada.");
                if (reporte.Evaluacion.ConsecuenciaRecomendada is null)
                    throw new ConflictoOperacionException(
                        "La evaluación no tiene una consecuencia recomendada.");
                var esRevocacion = reporte.Evaluacion.ConsecuenciaRecomendada
                    == ConsecuenciaPermanencia.Revocacion;
                if (!esRevocacion && command.CodigoOtp is not null)
                    throw new SolicitudInvalidaException("Solo la revocación académica admite OTP.");
                var beca = await _becas.ObtenerBecaParaActualizarAsync(reporte.BecaId, token)
                    ?? throw new RecursoNoEncontradoException("beca", reporte.BecaId);
                if (beca.PeriodoVigenteActualId != reporte.PeriodoAcademicoId
                    || beca.Estado is not (EstadoBeca.Activa or EstadoBeca.Suspendida))
                    throw new ConflictoOperacionException(
                        "El estado de la beca y el reporte no admiten la consecuencia.");
                var intentoRevocacion = esRevocacion
                    ? await _intentosRevocacion.ObtenerAsync(reporte.Id, token)
                    : null;
                if (intentoRevocacion is { OtpIntentado: true }
                    && !string.IsNullOrWhiteSpace(command.CodigoOtp))
                    throw new ConflictoOperacionException(
                        "La autorización ya fue intentada. Espere la conciliación antes de enviar otro código.");
                if (esRevocacion && string.IsNullOrWhiteSpace(command.CodigoOtp)
                    && intentoRevocacion is not { OtpIntentado: true })
                    throw new SolicitudInvalidaException(
                        "La revocación académica requiere un código OTP.");
                if (esRevocacion && (string.IsNullOrWhiteSpace(reporte.Evaluacion.MotivoDecision)
                    || reporte.Evaluacion.MotivoDecision.Trim().Length < 10))
                    throw new ConflictoOperacionException(
                        "La revocación académica requiere una justificación aprobada.");
                if (reporte.Evaluacion.ConsecuenciaRecomendada == ConsecuenciaPermanencia.Suspension
                    && (string.IsNullOrWhiteSpace(reporte.Evaluacion.MotivoDecision)
                        || reporte.Evaluacion.MotivoDecision.Trim().Length < 10
                        || string.IsNullOrWhiteSpace(reporte.Evaluacion.SiguientePasoBecario)))
                    throw new ConflictoOperacionException(
                        "La suspensión académica requiere el motivo y los requisitos aprobados.");

                CalendarioDesembolso? calendario = null;
                MovimientoPresupuestoPrograma? movimiento = null;
                IntencionMovimientoFinanciero? intencion = null;
                if (reporte.Evaluacion.ConsecuenciaRecomendada is
                    ConsecuenciaPermanencia.Suspension or ConsecuenciaPermanencia.Revocacion)
                {
                    if (!esRevocacion && beca.Estado != EstadoBeca.Activa)
                        throw new ConflictoOperacionException("Solo se puede suspender una beca activa.");
                    await _movimientos.AsegurarDisponibleAsync(token);
                    movimiento = new MovimientoPresupuestoPrograma(
                        beca.ProgramaBecaId, beca.Id, beca.PeriodoVigenteActualId,
                        beca.Id, esRevocacion
                            ? TipoMovimientoPresupuestoPrograma.Revocacion
                            : TipoMovimientoPresupuestoPrograma.Suspension,
                        beca.MontoComprometidoPeriodoActual,
                        $"{(esRevocacion ? "revocacion" : "suspension")}-academica-{beca.Id:N}-{reporte.Evaluacion.Id:N}");
                    if ((await _intenciones.ObtenerPorBecaAsync(beca.Id, token))
                        .Any(pendiente => pendiente.Movimiento.ClaveIdempotencia != movimiento.ClaveIdempotencia))
                        throw new ConflictoOperacionException("La beca tiene otra coordinación financiera pendiente.");
                    if (!esRevocacion)
                    {
                        intencion = await _intenciones.ObtenerAsync(
                            movimiento.ClaveIdempotencia, token);
                        if (intencion is not null
                            && (intencion.Movimiento != movimiento
                                || intencion.ConsecuenciaAcademica != command))
                            throw new ConflictoOperacionException(
                                "Existe una consecuencia académica pendiente distinta.");
                    }
                    calendario = await _calendarios.ObtenerPorBecaYPeriodoAsync(
                        beca.Id, beca.PeriodoVigenteActualId, token);
                    if (esRevocacion)
                        ValidarRevocacionAntesDeOtp(beca, calendario);
                }

                var autorizacionOtpId = esRevocacion
                    ? intentoRevocacion?.AutorizacionOtpId
                        ?? (_contextoActual.AutorizacionOtpId is { } id && id != Guid.Empty
                            ? id
                            : throw new SolicitudInvalidaException(
                                "Falta la autorización OTP de revocación académica."))
                    : (Guid?)null;
                if (intentoRevocacion is not null
                    && ((_contextoActual.AutorizacionOtpId is { } authId
                            && authId != Guid.Empty
                            && authId != intentoRevocacion.AutorizacionOtpId)
                        || (_contextoActual.UsuarioId is { } usuarioId
                            && usuarioId != intentoRevocacion.UsuarioId)))
                    throw new ConflictoOperacionException(
                        "El intento OTP académico pertenece a otra autorización o usuario.");
                var contexto = intencion?.Contexto
                    ?? (intentoRevocacion is not null
                        ? new Domain.Otorgamiento.ValueObjects.ContextoOperacion(
                            intentoRevocacion.UsuarioId,
                            intentoRevocacion.CorrelacionId,
                            intentoRevocacion.FechaOperacion,
                            reporte.Evaluacion.MotivoDecision,
                            intentoRevocacion.AutorizacionOtpId)
                        : ContextoAplicacion.Crear(
                            _contextoActual, _reloj,
                            reporte.Evaluacion.MotivoDecision,
                            autorizacionOtpId: autorizacionOtpId, incluirOtpDePeticion: false));
                if (movimiento is not null)
                {
                    var reintento = intencion is not null || intentoRevocacion?.Recibo is not null;
                    try
                    {
                        if (esRevocacion)
                        {
                            var justificacion = reporte.Evaluacion.MotivoDecision!.Trim();
                            var huellaPayload = Convert.ToHexString(SHA256.HashData(
                                Encoding.UTF8.GetBytes($"{beca.Id:N}|{justificacion}")));
                            var huellaVinculacion = CalculadorHuellaVinculacionOtp.Calcular(
                                autorizacionOtpId!.Value, contexto.UsuarioAutorId,
                                TipoOperacionOTP.RevocarBeca, "BECA", beca.Id,
                                huellaPayload);
                            var claveOtp = $"otp-{autorizacionOtpId.Value:N}";
                            if (intentoRevocacion is null)
                            {
                                var reservada = await _intentosRevocacion.ReservarAsync(
                                    reporte.Id, beca.Id, autorizacionOtpId.Value,
                                    contexto.UsuarioAutorId, huellaPayload,
                                    huellaVinculacion, contexto, token);
                                intentoRevocacion = await _intentosRevocacion.ObtenerAsync(
                                    reporte.Id, token);
                                if (!reservada && intentoRevocacion is null)
                                    throw new ConflictoOperacionException(
                                        "No se pudo recuperar la intención OTP académica.");
                            }
                            if (intentoRevocacion!.BecaId != beca.Id
                                || intentoRevocacion.AutorizacionOtpId != autorizacionOtpId
                                || intentoRevocacion.UsuarioId != contexto.UsuarioAutorId
                                || intentoRevocacion.ClaveIdempotencia != claveOtp)
                                throw new ConflictoOperacionException(
                                    "La revocación académica tiene otra intención OTP pendiente.");
                            if (intentoRevocacion.HuellaPayloadOtp.All(caracter => caracter == '0')
                                && intentoRevocacion.HuellaVinculacionOtp.All(caracter => caracter == '0'))
                            {
                                await _intentosRevocacion.ActualizarVinculacionOtpAsync(
                                    reporte.Id, huellaPayload, huellaVinculacion, token);
                                intentoRevocacion = intentoRevocacion with
                                {
                                    HuellaPayloadOtp = huellaPayload,
                                    HuellaVinculacionOtp = huellaVinculacion
                                };
                            }
                            if (intentoRevocacion.HuellaPayloadOtp != huellaPayload
                                || intentoRevocacion.HuellaVinculacionOtp != huellaVinculacion)
                                throw new ConflictoOperacionException(
                                    "La huella OTP no coincide con la revocación aprobada.");

                            autorizacionIntentada = intentoRevocacion.AutorizacionOtpId;
                            var recibo = intentoRevocacion.Recibo
                                ?? await ConsumirOConsultarOtpAsync(
                                    intentoRevocacion, beca.Id, huellaPayload,
                                    command.CodigoOtp!, token);
                            await _intentosRevocacion.GuardarReciboOtpAsync(
                                reporte.Id, recibo, token);
                            beca.Revocar(contexto);
                            calendario?.CancelarCuotasFuturasPorRevocacion(
                                beca.Id, beca.Estado, contexto);
                        }
                        else
                        {
                            var suspension = beca.Suspender(TipoSuspensionBeca.IncumplimientoAcademico,
                                reporte.Evaluacion.MotivoDecision
                                    ?? throw new InvalidOperationException("Falta el motivo aprobado."),
                                reporte.Evaluacion.SiguientePasoBecario
                                    ?? throw new InvalidOperationException("Faltan los requisitos aprobados."),
                                DateOnly.FromDateTime(contexto.Fecha.UtcDateTime),
                                null, true, contexto);
                            calendario?.SuspenderCuotasProgramadas(beca.Id, beca.Estado,
                                suspension.Id, null, contexto);
                        }
                    }
                    catch (InvalidOperationException excepcion)
                    {
                        throw new ConflictoOperacionException(excepcion.Message);
                    }
                    if (!esRevocacion && intencion is null)
                    {
                        intencion = new IntencionMovimientoFinanciero(movimiento,
                            null, null, contexto, ConsecuenciaAcademica: command,
                            RolAutor: _contextoActual.RolAutor, NombreAutor: _contextoActual.NombreAutor);
                        await _intenciones.GuardarAsync(intencion, token);
                    }
                    var acuse = reintento
                        ? await _movimientos.ConsultarAsync(movimiento.ProgramaBecaId, movimiento.ClaveIdempotencia, token)
                        : null;
                    if (acuse is null)
                        await _movimientos.RegistrarAsync(movimiento, token);
                    else
                        acuse.ValidarContra(movimiento);
                }
                try
                {
                    reporte.MarcarConsecuenciaAplicada(contexto);
                }
                catch (InvalidOperationException excepcion)
                {
                    throw new ConflictoOperacionException(excepcion.Message);
                }
                resultado = EvaluacionPermanenciaDto.Desde(reporte.Evaluacion);
                var consecuenciaEvento = reporte.EventosDominio
                    .OfType<ConsecuenciaPermanenciaAplicadaEvento>()
                    .Single();
                await _outbox.EncolarAsync(consecuenciaEvento, reporte.Version, token);
                if (movimiento is not null)
                {
                    if (esRevocacion)
                        await _outbox.EncolarMensajeAsync(
                            FabricaEventosAuditoria.CrearFinalizacionPorRevocacion(beca, contexto), token);
                    var tipoDecision = esRevocacion ? "REVOCACION" : "SUSPENSION";
                    var historial = beca.EventosDominio.OfType<HistorialEstadoBecaRegistradoEvento>().Last();
                    await _outbox.EncolarMensajeAsync(
                        FabricaEventosAuditoria.CrearDecision(
                            tipoDecision,
                            "Beca",
                            beca.Id,
                            historial.EstadoAnterior,
                            historial.EstadoNuevo,
                            reporte.Evaluacion.MotivoDecision
                                ?? "Consecuencia académica confirmada",
                            beca.Id,
                            beca.ProgramaBecaId,
                            beca.PostulanteEstudianteId,
                            contexto,
                            beca.Version,
                            intencion is null ? _contextoActual.RolAutor : intencion.RolAutor,
                            intencion is null ? _contextoActual.NombreAutor : intencion.NombreAutor,
                            "COORDINADOR_PROGRAMA",
                            "Coordinador de becas",
                            historial.EventId),
                        token);
                    foreach (var evento in beca.EventosDominio)
                        await _outbox.EncolarAsync(evento, beca.Version, token);
                    if (calendario is not null)
                        foreach (var evento in calendario.EventosDominio)
                            await _outbox.EncolarAsync(evento, calendario.Version, token);
                    if (!esRevocacion)
                        await _intenciones.EliminarEnTransaccionAsync(
                            movimiento.ClaveIdempotencia, token);
                    else
                        await _intentosRevocacion.EliminarEnTransaccionAsync(
                            reporte.Id, autorizacionOtpId!.Value, token);
                }
                await _unidadDeTrabajo.GuardarCambiosAsync(token);
            }, cancellationToken);
        }
        catch (OperacionNoPermitidaException excepcion)
            when (EsRechazoInequivoco(excepcion.Message)
                && autorizacionIntentada is { } autorizacionOtpId
                && autorizacionOtpId != Guid.Empty)
        {
            await _intentosRevocacion.LiberarTrasRechazoAsync(
                command.ReporteAcademicoId, autorizacionOtpId, cancellationToken);
            throw;
        }
        return resultado ?? throw new InvalidOperationException(
            "La aplicación no produjo un resultado.");
    }

    private static void ValidarRevocacionAntesDeOtp(
        Beca beca, CalendarioDesembolso? calendario)
    {
        if (!TransicionesBeca.Tabla.EsPermitida(beca.Estado, EstadoBeca.Revocada)
            || beca.Oferta?.Estado == EstadoOferta.PendienteRespuesta)
            throw new ConflictoOperacionException(
                "La beca no admite revocación académica en su estado actual.");
        if (calendario is null)
            return;
        if (calendario.BecaId != beca.Id
            || calendario.PeriodoAcademicoId != beca.PeriodoVigenteActualId
            || calendario.Desembolsos.Any(cuota => cuota.EsVigente
                && cuota.Estado is EstadoDesembolso.Programado or EstadoDesembolso.Suspendido
                && !TransicionesDesembolso.Tabla.EsPermitida(
                    cuota.Estado, EstadoDesembolso.Cancelado)))
            throw new ConflictoOperacionException(
                "El calendario no admite cancelar las cuotas de la beca revocada.");
    }

    private static bool EsRechazoInequivoco(string? codigo)
        => codigo is "OTP_INVALIDO" or "OTP_BLOQUEADO" or "OTP_EXPIRADO"
            or "OTP_NO_ENCONTRADO";

    private async Task<ReciboConsumoOtp> ConsumirOConsultarOtpAsync(
        IntentoRevocacionAcademica intento, Guid becaId, string huellaPayload,
        string codigoOtp, CancellationToken token)
    {
        if (intento.OtpIntentado)
            return await ConsultarOtpConsumidoAsync(intento, becaId, huellaPayload, token);
        await _intentosRevocacion.MarcarOtpIntentadoAsync(intento.ReporteId, token);
        ResultadoConsumoOtp resultado;
        try
        {
            resultado = await _otp.ConsumirAsync(intento.AutorizacionOtpId,
                intento.UsuarioId, TipoOperacionOTP.RevocarBeca, "BECA", becaId,
                huellaPayload, codigoOtp, token);
        }
        catch (DependenciaNoDisponibleException)
        {
            return await ConsultarOtpConsumidoAsync(intento, becaId, huellaPayload, token);
        }
        if (!resultado.Consumido)
        {
            throw new OperacionNoPermitidaException(resultado.CodigoError ?? "OTP_RECHAZADO");
        }
        return ValidarRecibo(resultado.Recibo, intento.AutorizacionOtpId,
            intento.ClaveIdempotencia, intento.HuellaVinculacionOtp);
    }

    private async Task<ReciboConsumoOtp> ConsultarOtpConsumidoAsync(
        IntentoRevocacionAcademica intento, Guid becaId, string huellaPayload,
        CancellationToken token)
    {
        var estado = await _otp.ConsultarConsumoAsync(intento.AutorizacionOtpId,
            intento.UsuarioId, TipoOperacionOTP.RevocarBeca, "BECA", becaId,
            huellaPayload, token);
        if (estado?.Estado is EstadoConciliacionOtp.Expirado or EstadoConciliacionOtp.Bloqueado
            && estado.AutorizacionOtpId == intento.AutorizacionOtpId
            && estado.ClaveIdempotencia == intento.ClaveIdempotencia
            && estado.HuellaVinculacion == intento.HuellaVinculacionOtp
            && estado.ReciboConsumoId is null && estado.FechaConsumoUtc is null)
            throw new OperacionNoPermitidaException(
                estado.Estado == EstadoConciliacionOtp.Expirado ? "OTP_EXPIRADO" : "OTP_BLOQUEADO");
        if (estado is null || !estado.ConsumoConfirmado)
            throw new DependenciaNoDisponibleException("MS-PLT");
        return ValidarRecibo(estado.Recibo, intento.AutorizacionOtpId,
            intento.ClaveIdempotencia, intento.HuellaVinculacionOtp);
    }

    private static ReciboConsumoOtp ValidarRecibo(ReciboConsumoOtp? recibo,
        Guid autorizacionOtpId, string claveIdempotencia, string huellaVinculacion)
    {
        if (recibo is null || recibo.ReciboConsumoId == Guid.Empty
            || recibo.AutorizacionOtpId != autorizacionOtpId
            || recibo.ClaveIdempotencia != claveIdempotencia
            || recibo.HuellaVinculacion != huellaVinculacion)
            throw new DependenciaNoDisponibleException("MS-PLT");
        return recibo;
    }
}
