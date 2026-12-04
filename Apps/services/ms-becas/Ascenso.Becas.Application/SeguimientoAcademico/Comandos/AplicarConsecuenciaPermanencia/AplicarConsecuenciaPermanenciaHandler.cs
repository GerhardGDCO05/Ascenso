using System.Security.Cryptography;
using System.Text;
using Ascenso.Becas.Application.Comun;
using Ascenso.Becas.Application.Despacho;
using Ascenso.Becas.Application.Excepciones;
using Ascenso.Becas.Application.Otorgamiento;
using Ascenso.Becas.Application.Otorgamiento.Puertos;
using Ascenso.Becas.Application.SeguimientoAcademico.Dtos;
using Ascenso.Becas.Application.SeguimientoAcademico.Puertos;
using Ascenso.Becas.Domain.Desembolsos.Agregados;
using Ascenso.Becas.Domain.Enums;
using Ascenso.Becas.Domain.Otorgamiento.Agregados;
using Ascenso.Becas.Domain.Ports;
using Ascenso.Becas.Domain.SeguimientoAcademico.Eventos;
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
            var esRevocacion = reporte.Evaluacion.ConsecuenciaRecomendada
                == ConsecuenciaPermanencia.Revocacion;
            if (esRevocacion && string.IsNullOrWhiteSpace(command.CodigoOtp))
                throw new SolicitudInvalidaException(
                    "La revocación académica requiere un código OTP.");
            if (esRevocacion && (string.IsNullOrWhiteSpace(reporte.Evaluacion.MotivoDecision)
                || reporte.Evaluacion.MotivoDecision.Trim().Length < 10))
                throw new ConflictoOperacionException(
                    "La revocación académica requiere una justificación aprobada.");
            if (reporte.Evaluacion.ConsecuenciaRecomendada == ConsecuenciaPermanencia.Suspension
                && (string.IsNullOrWhiteSpace(reporte.Evaluacion.MotivoDecision)
                    || string.IsNullOrWhiteSpace(reporte.Evaluacion.SiguientePasoBecario)))
                throw new ConflictoOperacionException(
                    "La suspensión académica requiere el motivo y los requisitos aprobados.");

            Beca? beca = null;
            CalendarioDesembolso? calendario = null;
            MovimientoPresupuestoPrograma? movimiento = null;
            IntencionMovimientoFinanciero? intencion = null;
            if (reporte.Evaluacion.ConsecuenciaRecomendada is
                ConsecuenciaPermanencia.Suspension or ConsecuenciaPermanencia.Revocacion)
            {
                beca = await _becas.ObtenerBecaParaActualizarAsync(reporte.BecaId, token)
                    ?? throw new RecursoNoEncontradoException("beca", reporte.BecaId);
                if ((esRevocacion
                        ? beca.Estado is not (EstadoBeca.Activa or EstadoBeca.Suspendida)
                        : beca.Estado != EstadoBeca.Activa)
                    || beca.PeriodoVigenteActualId != reporte.PeriodoAcademicoId)
                    throw new ConflictoOperacionException(
                        "El estado de la beca y el reporte no admiten la consecuencia.");
                await _movimientos.AsegurarDisponibleAsync(token);
                movimiento = new MovimientoPresupuestoPrograma(
                    beca.ProgramaBecaId, beca.Id, beca.PeriodoVigenteActualId,
                    beca.Id, esRevocacion
                        ? TipoMovimientoPresupuestoPrograma.Revocacion
                        : TipoMovimientoPresupuestoPrograma.Suspension,
                    beca.MontoComprometidoPeriodoActual,
                    $"{(esRevocacion ? "revocacion" : "suspension")}-academica-{beca.Id:N}-{reporte.Evaluacion.Id:N}");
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
                ? _contextoActual.AutorizacionOtpId is { } id && id != Guid.Empty
                    ? id
                    : throw new SolicitudInvalidaException(
                        "Falta la autorización OTP de revocación académica.")
                : (Guid?)null;
            var contexto = intencion?.Contexto ?? ContextoAplicacion.Crear(
                _contextoActual, _reloj, reporte.Evaluacion.MotivoDecision,
                autorizacionOtpId: autorizacionOtpId);
            if (beca is not null && movimiento is not null)
            {
                try
                {
                    if (esRevocacion)
                    {
                        var justificacion = reporte.Evaluacion.MotivoDecision!.Trim();
                        var huella = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
                            $"{beca.Id:N}|{justificacion}")));
                        if (!await _intentosRevocacion.ReservarAsync(reporte.Id, beca.Id,
                            autorizacionOtpId!.Value, contexto.UsuarioAutorId, token))
                            throw new ConflictoOperacionException(
                                "La revocación académica tiene un intento OTP pendiente de conciliación.");
                        var otp = await _otp.ConsumirAsync(autorizacionOtpId!.Value,
                            contexto.UsuarioAutorId, TipoOperacionOTP.RevocarBeca,
                            "BECA", beca.Id, huella, command.CodigoOtp!, token);
                        if (!otp.Consumido)
                        {
                            if (EsRechazoInequivoco(otp.CodigoError))
                                await _intentosRevocacion.LiberarTrasRechazoAsync(
                                    reporte.Id, autorizacionOtpId.Value, token);
                            throw new OperacionNoPermitidaException(otp.CodigoError ?? "OTP_RECHAZADO");
                        }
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
                if (!esRevocacion)
                {
                    intencion ??= new IntencionMovimientoFinanciero(movimiento,
                        null, null, contexto, ConsecuenciaAcademica: command);
                    await _intenciones.GuardarAsync(intencion, token);
                }
                await _movimientos.RegistrarAsync(movimiento, token);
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
            foreach (var evento in reporte.EventosDominio
                .OfType<ConsecuenciaPermanenciaAplicadaEvento>())
                await _outbox.EncolarAsync(evento, reporte.Version, token);
            if (beca is not null && movimiento is not null)
            {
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
}
