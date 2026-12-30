using System.Security.Cryptography;
using System.Text;
using Ascenso.Becas.Application.Comun;
using Ascenso.Becas.Application.Despacho;
using Ascenso.Becas.Application.Excepciones;
using Ascenso.Becas.Application.IntegracionEventos;
using Ascenso.Becas.Application.Otorgamiento.Puertos;
using Ascenso.Becas.Application.Otorgamiento.Servicios;
using Ascenso.Becas.Domain.Desembolsos.Agregados;
using Ascenso.Becas.Domain.Enums;
using Ascenso.Becas.Domain.Otorgamiento.Agregados;
using Ascenso.Becas.Domain.Otorgamiento.Eventos;
using Ascenso.Becas.Domain.Ports;
using Ascenso.Becas.Domain.Servicios;
using Microsoft.Extensions.Logging;

namespace Ascenso.Becas.Application.Otorgamiento.Comandos.CicloVidaBeca;

/// <summary>
/// Coordina beca y calendario bajo el mismo bloqueo de beca y la misma transacción local.
/// Los movimientos remotos se registran con intención durable antes de cambiar el estado local.
/// </summary>
public sealed class CasosUsoCicloVidaBeca :
    ICommandHandler<SuspenderBecaCommand, Guid>,
    ICommandHandler<ReanudarBecaCommand, Guid>,
    ICommandHandler<RevocarBecaDefinitivamenteCommand>
{
    private readonly IBecaRepository _becas;
    private readonly ICalendarioDesembolsoRepository _calendarios;
    private readonly IUnitOfWork _unidadDeTrabajo;
    private readonly IContextoOperacionActual _contextoActual;
    private readonly IClock _reloj;
    private readonly IOtpClient _otp;
    private readonly IOutboxBeca _outbox;
    private readonly IProgramadorExpiracionOfertas _programador;
    private readonly ILogger<CasosUsoCicloVidaBeca> _logger;
    private readonly IMovimientoPresupuestoPrograma _movimientos;
    private readonly IIntencionAceptacionOfertaStore _aceptaciones;
    private readonly IIntencionMovimientoFinancieroStore _intencionesFinancieras;

    public CasosUsoCicloVidaBeca(
        IBecaRepository becas,
        ICalendarioDesembolsoRepository calendarios,
        IUnitOfWork unidadDeTrabajo,
        IContextoOperacionActual contextoActual,
        IClock reloj,
        IOtpClient otp,
        IOutboxBeca outbox,
        IProgramadorExpiracionOfertas programador,
        ILogger<CasosUsoCicloVidaBeca> logger,
        IMovimientoPresupuestoPrograma movimientos,
        IIntencionAceptacionOfertaStore aceptaciones,
        IIntencionMovimientoFinancieroStore intencionesFinancieras)
    {
        _becas = becas ?? throw new ArgumentNullException(nameof(becas));
        _calendarios = calendarios ?? throw new ArgumentNullException(nameof(calendarios));
        _unidadDeTrabajo = unidadDeTrabajo ?? throw new ArgumentNullException(nameof(unidadDeTrabajo));
        _contextoActual = contextoActual ?? throw new ArgumentNullException(nameof(contextoActual));
        _reloj = reloj ?? throw new ArgumentNullException(nameof(reloj));
        _otp = otp ?? throw new ArgumentNullException(nameof(otp));
        _outbox = outbox ?? throw new ArgumentNullException(nameof(outbox));
        _programador = programador ?? throw new ArgumentNullException(nameof(programador));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _movimientos = movimientos ?? throw new ArgumentNullException(nameof(movimientos));
        _aceptaciones = aceptaciones ?? throw new ArgumentNullException(nameof(aceptaciones));
        _intencionesFinancieras = intencionesFinancieras
            ?? throw new ArgumentNullException(nameof(intencionesFinancieras));
    }

    public Task<Guid> HandleAsync(
        SuspenderBecaCommand command, CancellationToken cancellationToken = default)
        => SuspenderAsync(command, null, cancellationToken);

    private async Task<Guid> SuspenderAsync(SuspenderBecaCommand command,
        MovimientoPresupuestoPrograma? esperado, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command.Tipo != TipoSuspensionBeca.Manual)
            throw new OperacionNoPermitidaException(
                "La suspensión académica o por pausa exige su caso de uso propietario.");

        Guid suspensionId = Guid.Empty;
        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async token =>
        {
            var beca = await ObtenerBecaBloqueadaAsync(command.BecaId, token);
            if (beca.Estado != EstadoBeca.Activa)
                throw new ConflictoOperacionException("La beca debe estar activa para suspenderse.");
            await _movimientos.AsegurarDisponibleAsync(token);
            var version = beca.Version;
            var monto = beca.ObtenerSaldoReservaVigente();
            var calendario = await ObtenerCalendarioActualAsync(beca, token);
            var movimiento = CrearMovimiento(beca,
                TipoMovimientoPresupuestoPrograma.Suspension, monto, version);
            await ExigirSinOtraIntencionFinancieraAsync(
                beca.Id, movimiento.ClaveIdempotencia, token);
            var (intencion, reintento) = await PrepararIntencionAsync(movimiento, esperado,
                command, null, token);
            var contexto = intencion.Contexto;
            var suspension = beca.Suspender(command.Tipo, command.Motivo,
                command.RequisitosParaReanudar, command.FechaInicio,
                command.FechaRevision, command.EsIndefinida, contexto);
            calendario?.SuspenderCuotasProgramadas(beca.Id, beca.Estado,
                suspension.Id, null, contexto);

            await AsegurarMovimientoAsync(intencion, reintento, token);

            await EncolarEventosAsync(beca, calendario, contexto, "SUSPENSION", token, intencion);
            await _intencionesFinancieras.EliminarEnTransaccionAsync(
                movimiento.ClaveIdempotencia, token);
            await _unidadDeTrabajo.GuardarCambiosAsync(token);
            suspensionId = suspension.Id;
        }, cancellationToken);
        return suspensionId;
    }

    public Task<Guid> HandleAsync(
        ReanudarBecaCommand command, CancellationToken cancellationToken = default)
        => ReanudarAsync(command, null, cancellationToken);

    private async Task<Guid> ReanudarAsync(ReanudarBecaCommand command,
        MovimientoPresupuestoPrograma? esperado, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        Guid suspensionId = Guid.Empty;
        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async token =>
        {
            var beca = await ObtenerBecaBloqueadaAsync(command.BecaId, token);
            if (beca.Estado != EstadoBeca.Suspendida)
                throw new ConflictoOperacionException("La beca debe estar suspendida para reanudarse.");
            await _movimientos.AsegurarDisponibleAsync(token);
            var version = beca.Version;
            var monto = beca.ObtenerSaldoReservaVigente();
            var calendario = await ObtenerCalendarioActualAsync(beca, token);
            var movimiento = CrearMovimiento(beca,
                TipoMovimientoPresupuestoPrograma.Reanudacion, monto, version);
            await ExigirSinOtraIntencionFinancieraAsync(
                beca.Id, movimiento.ClaveIdempotencia, token);
            var (intencion, reintento) = await PrepararIntencionAsync(movimiento, esperado,
                null, command, token);
            var contexto = intencion.Contexto;
            var suspension = beca.Reactivar(contexto);
            calendario?.ReanudarCuotasSuspendidas(beca.Id, beca.Estado,
                suspension.Id, contexto);

            await AsegurarMovimientoAsync(intencion, reintento, token);

            await EncolarEventosAsync(beca, calendario, contexto, "REANUDACION", token, intencion);
            await _intencionesFinancieras.EliminarEnTransaccionAsync(
                movimiento.ClaveIdempotencia, token);
            await _unidadDeTrabajo.GuardarCambiosAsync(token);
            suspensionId = suspension.Id;
        }, cancellationToken);
        return suspensionId;
    }

    public async Task HandleAsync(
        RevocarBecaDefinitivamenteCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (string.IsNullOrWhiteSpace(command.CodigoOtp))
            throw new OperacionNoPermitidaException("Falta el código OTP de revocación.");
        var autorizacionId = _contextoActual.AutorizacionOtpId is { } id && id != Guid.Empty
            ? id
            : throw new OperacionNoPermitidaException("Falta la autorización OTP de revocación.");

        Guid? ofertaPendienteId = null;
        string? referenciaJob = null;
        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async token =>
        {
            var beca = await ObtenerBecaBloqueadaAsync(command.BecaId, token);
            if (beca.Estado is not (EstadoBeca.Otorgada or EstadoBeca.Activa or EstadoBeca.Suspendida))
                throw new ConflictoOperacionException("La beca no admite revocación definitiva en su estado actual.");
            if (beca.Oferta?.Estado == EstadoOferta.PendienteRespuesta
                && await _aceptaciones.ObtenerAsync(beca.Oferta.Id, token) is not null)
                throw new ConflictoOperacionException(
                    "La oferta tiene una aceptación pendiente de coordinación.");
            if (string.IsNullOrWhiteSpace(command.Justificacion)
                || command.Justificacion.Trim().Length < 10 || command.Justificacion.Length > 2000)
                throw new SolicitudInvalidaException("La revocación requiere una justificación suficiente.");

            var version = beca.Version;
            var montoPendiente = beca.ObtenerSaldoReservaVigente();
            var calendario = await ObtenerCalendarioActualAsync(beca, token);
            var movimiento = CrearMovimiento(beca,
                TipoMovimientoPresupuestoPrograma.Revocacion, montoPendiente, version);
            await ExigirSinOtraIntencionFinancieraAsync(
                beca.Id, movimiento.ClaveIdempotencia, token);
            var justificacion = command.Justificacion.Trim();
            var huellaPayloadOtp = CalcularHuellaPayloadOtp(
                $"{beca.Id:N}|{justificacion}");
            var intencion = await ObtenerOCrearIntencionRevocacionAsync(
                movimiento, command, autorizacionId, huellaPayloadOtp, token);
            var revocacion = intencion.Revocacion!;
            var huellaVinculacion = CalculadorHuellaVinculacionOtp.Calcular(
                autorizacionId, revocacion.Contexto.UsuarioAutorId,
                TipoOperacionOTP.RevocarBeca, "BECA", beca.Id, huellaPayloadOtp);
            ValidarVinculacionPersistida(revocacion, huellaPayloadOtp, huellaVinculacion);
            if (revocacion.Recibo is not null)
                ValidarRecibo(revocacion.Recibo, autorizacionId,
                    $"otp-{autorizacionId:N}", huellaVinculacion);
            await _movimientos.AsegurarDisponibleAsync(token);
            if (revocacion.Recibo is null)
            {
                try
                {
                    var recibo = await ConsumirOConsultarOtpAsync(
                        revocacion, beca.Id, huellaPayloadOtp,
                        movimiento.ClaveIdempotencia, command.CodigoOtp,
                        token);
                    await _intencionesFinancieras.GuardarReciboOtpAsync(
                        movimiento.ClaveIdempotencia, recibo, token);
                }
                catch (OperacionNoPermitidaException)
                {
                    await _intencionesFinancieras.EliminarAsync(
                        movimiento.ClaveIdempotencia, token);
                    throw;
                }
            }

            (ofertaPendienteId, referenciaJob) = await CompletarRevocacionAsync(
                beca, calendario, intencion, token);
        }, cancellationToken);

        if (ofertaPendienteId.HasValue)
            await CanceladorExpiracionOferta.CancelarAsync(_programador, _logger,
                ofertaPendienteId.Value, referenciaJob);
    }

    public async Task ReconciliarRevocacionAsync(IntencionMovimientoFinanciero intencion,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(intencion);
        var revocacion = intencion.Revocacion
            ?? throw new ArgumentException("La intención no representa una revocación.", nameof(intencion));
        if (!revocacion.OtpConsumido && !revocacion.OtpIntentado)
            return;

        Guid? ofertaPendienteId = null;
        string? referenciaJob = null;
        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async token =>
        {
            var beca = await ObtenerBecaBloqueadaAsync(revocacion.BecaId, token);
            // El job pudo leer una intención que ya se resolvió o se sustituyó antes del bloqueo.
            if (await _intencionesFinancieras.ObtenerAsync(intencion.Movimiento.ClaveIdempotencia, token) != intencion)
                return;
            if (beca.Estado is not (EstadoBeca.Otorgada or EstadoBeca.Activa or EstadoBeca.Suspendida))
                throw new ConflictoOperacionException(
                    "La beca no admite revocación definitiva en su estado actual.");
            if (string.IsNullOrWhiteSpace(revocacion.Justificacion)
                || revocacion.Justificacion.Trim().Length < 10 || revocacion.Justificacion.Length > 2000
                || revocacion.Justificacion != revocacion.Contexto.Justificacion
                || revocacion.AutorizacionOtpId != revocacion.Contexto.AutorizacionOtpId)
                throw new ConflictoOperacionException(
                    "La intención de revocación no contiene una autorización válida.");
            if (beca.Oferta?.Estado == EstadoOferta.PendienteRespuesta
                && await _aceptaciones.ObtenerAsync(beca.Oferta.Id, token) is not null)
                throw new ConflictoOperacionException(
                    "La oferta tiene una aceptación pendiente de coordinación.");

            var calendario = await ObtenerCalendarioActualAsync(beca, token);
            var movimiento = CrearMovimiento(beca,
                TipoMovimientoPresupuestoPrograma.Revocacion,
                beca.ObtenerSaldoReservaVigente(), beca.Version);
            if (movimiento != intencion.Movimiento)
                throw new ConflictoOperacionException(
                    "El movimiento financiero no coincide con la intención de revocación.");

            await _movimientos.AsegurarDisponibleAsync(token);
            var huellaPayloadOtp = CalcularHuellaPayloadOtp(
                $"{beca.Id:N}|{revocacion.Justificacion}");
            var huellaVinculacion = CalculadorHuellaVinculacionOtp.Calcular(
                revocacion.AutorizacionOtpId,
                revocacion.Contexto.UsuarioAutorId,
                TipoOperacionOTP.RevocarBeca, "BECA", beca.Id,
                huellaPayloadOtp);
            ValidarVinculacionPersistida(
                revocacion, huellaPayloadOtp, huellaVinculacion);
            if (revocacion.Recibo is not null)
                ValidarRecibo(revocacion.Recibo,
                    revocacion.AutorizacionOtpId,
                    $"otp-{revocacion.AutorizacionOtpId:N}",
                    huellaVinculacion);
            else
            {
                ReciboConsumoOtp recibo;
                try
                {
                    recibo = await ConsultarOtpConsumidoAsync(
                        revocacion.AutorizacionOtpId, revocacion.Contexto.UsuarioAutorId,
                        beca.Id, huellaPayloadOtp, token);
                }
                catch (OperacionNoPermitidaException) when (!revocacion.OtpConsumido)
                {
                    await _intencionesFinancieras.EliminarEnTransaccionAsync(movimiento.ClaveIdempotencia, token);
                    return;
                }
                await _intencionesFinancieras.GuardarReciboOtpAsync(
                    movimiento.ClaveIdempotencia, recibo, token);
            }
            (ofertaPendienteId, referenciaJob) = await CompletarRevocacionAsync(
                beca, calendario, intencion, token);
        }, cancellationToken);

        if (ofertaPendienteId.HasValue)
            await CanceladorExpiracionOferta.CancelarAsync(_programador, _logger,
                ofertaPendienteId.Value, referenciaJob);
    }

    private async Task<Beca> ObtenerBecaBloqueadaAsync(Guid becaId, CancellationToken token)
        => await _becas.ObtenerBecaParaActualizarAsync(becaId, token)
            ?? throw new RecursoNoEncontradoException("beca", becaId);

    private static MovimientoPresupuestoPrograma CrearMovimiento(Beca beca,
        TipoMovimientoPresupuestoPrograma tipo, decimal monto, int version)
    {
        var oferta = tipo == TipoMovimientoPresupuestoPrograma.Revocacion && beca.Estado == EstadoBeca.Otorgada
            ? beca.Oferta : null;
        if (beca.Estado == EstadoBeca.Otorgada && oferta?.Estado != EstadoOferta.PendienteRespuesta)
            throw new ConflictoOperacionException("La beca otorgada requiere una oferta pendiente con reserva.");

        return new MovimientoPresupuestoPrograma(beca.ProgramaBecaId, beca.Id, beca.PeriodoVigenteActualId,
            oferta?.Id ?? beca.Id, tipo, monto,
            $"{tipo.ToString().ToLowerInvariant()}-{beca.Id:N}-{version}", oferta?.ReservaPresupuestoId);
    }

    public Task<Guid> ReconciliarTransicionAsync(IntencionMovimientoFinanciero pendiente,
        CancellationToken cancellationToken = default)
        => pendiente switch
        {
            { Suspension: { } suspender, Reanudacion: null } =>
                SuspenderAsync(suspender, pendiente.Movimiento, cancellationToken),
            { Reanudacion: { } reanudar, Suspension: null } =>
                ReanudarAsync(reanudar, pendiente.Movimiento, cancellationToken),
            _ => throw new ArgumentException("Se requiere una suspensión o reanudación.", nameof(pendiente))
        };

    private async Task AsegurarMovimientoAsync(IntencionMovimientoFinanciero intencion,
        bool reintento, CancellationToken token)
    {
        if (!reintento)
            await _intencionesFinancieras.GuardarAsync(intencion, token);
        await RegistrarOConciliarAsync(intencion.Movimiento, reintento, token);
    }

    private async Task RegistrarOConciliarAsync(MovimientoPresupuestoPrograma movimiento,
        bool reintento, CancellationToken token)
    {
        if (reintento)
        {
            var acuse = await _movimientos.ConsultarAsync(
                movimiento.ProgramaBecaId, movimiento.ClaveIdempotencia, token);
            if (acuse is not null)
            {
                acuse.ValidarContra(movimiento);
                return;
            }
        }

        await _movimientos.RegistrarAsync(movimiento, token);
    }

    private async Task<(IntencionMovimientoFinanciero Intencion, bool Reintento)> PrepararIntencionAsync(
        MovimientoPresupuestoPrograma movimiento, MovimientoPresupuestoPrograma? esperado,
        SuspenderBecaCommand? suspension, ReanudarBecaCommand? reanudacion,
        CancellationToken token)
    {
        var existente = await _intencionesFinancieras.ObtenerAsync(
            movimiento.ClaveIdempotencia, token);
        // El job leyó la intención antes de bloquear la beca. Otra ejecución pudo
        // resolverla e incluso completar el ciclo contrario mientras esperaba.
        if (esperado is not null && (existente is null || esperado != movimiento))
            throw new ConflictoOperacionException("La transición pendiente ya no corresponde a esta beca.");
        if (existente is not null)
        {
            if (existente.Movimiento != movimiento
                || existente.Suspension != suspension
                || existente.Reanudacion != reanudacion)
                throw new ConflictoOperacionException(
                    "Existe una operación financiera pendiente distinta para esta versión de la beca.");
            return (existente, true);
        }

        var justificacion = suspension?.Justificacion ?? reanudacion!.Justificacion;
        return (new IntencionMovimientoFinanciero(movimiento,
            suspension, reanudacion,
            ContextoAplicacion.Crear(_contextoActual, _reloj, justificacion, incluirOtpDePeticion: false),
            RolAutor: _contextoActual.RolAutor, NombreAutor: _contextoActual.NombreAutor), false);
    }

    private async Task ExigirSinOtraIntencionFinancieraAsync(Guid becaId,
        string claveIdempotencia, CancellationToken token)
    {
        var pendientes = await _intencionesFinancieras.ObtenerPorBecaAsync(becaId, token);
        if (pendientes.Any(intencion =>
                intencion.Movimiento.ClaveIdempotencia != claveIdempotencia)
            || await _intencionesFinancieras.TieneRevocacionAcademicaPendienteAsync(becaId, token))
            throw new ConflictoOperacionException(
                "La beca tiene otra coordinación financiera pendiente.");
    }

    private async Task<IntencionMovimientoFinanciero> ObtenerOCrearIntencionRevocacionAsync(
        MovimientoPresupuestoPrograma movimiento,
        RevocarBecaDefinitivamenteCommand command, Guid autorizacionId,
        string huellaPayloadOtp,
        CancellationToken token)
    {
        var existente = await _intencionesFinancieras.ObtenerAsync(
            movimiento.ClaveIdempotencia, token);
        if (existente is not null)
        {
            var revocacionExistente = existente.Revocacion;
            if (existente.Movimiento != movimiento || revocacionExistente is null
                || revocacionExistente.BecaId != command.BecaId
                || revocacionExistente.Justificacion != command.Justificacion.Trim()
                || revocacionExistente.AutorizacionOtpId != autorizacionId
                || revocacionExistente.Contexto.AutorizacionOtpId != autorizacionId
                || revocacionExistente.Contexto.UsuarioAutorId != _contextoActual.UsuarioId
                || (revocacionExistente.HuellaPayloadOtp is not null
                    && revocacionExistente.HuellaPayloadOtp != huellaPayloadOtp))
                throw new ConflictoOperacionException(
                    "Existe una intención financiera distinta para esta revocación.");
            return existente;
        }

        var justificacion = command.Justificacion.Trim();
        var contexto = ContextoAplicacion.Crear(_contextoActual, _reloj,
            justificacion, autorizacionOtpId: autorizacionId);
        var intencion = new IntencionMovimientoFinanciero(movimiento, null, null,
            contexto, Revocacion: new IntencionRevocacionBeca(
                command.BecaId, justificacion, autorizacionId, contexto,
                HuellaPayloadOtp: huellaPayloadOtp,
                HuellaVinculacion: CalculadorHuellaVinculacionOtp.Calcular(
                    autorizacionId, contexto.UsuarioAutorId,
                    TipoOperacionOTP.RevocarBeca, "BECA", command.BecaId,
                    huellaPayloadOtp),
                ClaveIdempotencia: $"otp-{autorizacionId:N}"),
            RolAutor: _contextoActual.RolAutor, NombreAutor: _contextoActual.NombreAutor);
        await _intencionesFinancieras.GuardarAsync(intencion, token);
        return intencion;
    }

    private async Task<ReciboConsumoOtp> ConsumirOConsultarOtpAsync(
        IntencionRevocacionBeca revocacion, Guid becaId,
        string huellaPayloadOtp, string claveMovimiento,
        string codigoOtp, CancellationToken token)
    {
        if (revocacion.OtpIntentado || revocacion.OtpConsumido)
            return await ConsultarOtpConsumidoAsync(
                revocacion.AutorizacionOtpId,
                revocacion.Contexto.UsuarioAutorId, becaId,
                huellaPayloadOtp, token);

        await _intencionesFinancieras.MarcarOtpIntentadoAsync(claveMovimiento, token);
        ResultadoConsumoOtp resultado;
        try
        {
            resultado = await _otp.ConsumirAsync(
                revocacion.AutorizacionOtpId,
                revocacion.Contexto.UsuarioAutorId,
                TipoOperacionOTP.RevocarBeca, "BECA", becaId,
                huellaPayloadOtp, codigoOtp, token);
        }
        catch (DependenciaNoDisponibleException)
        {
            return await ConsultarOtpConsumidoAsync(
                revocacion.AutorizacionOtpId,
                revocacion.Contexto.UsuarioAutorId, becaId,
                huellaPayloadOtp, token);
        }

        if (!resultado.Consumido)
            throw new OperacionNoPermitidaException(
                resultado.CodigoError ?? "OTP_RECHAZADO");
        return ValidarRecibo(resultado.Recibo,
            revocacion.AutorizacionOtpId,
            $"otp-{revocacion.AutorizacionOtpId:N}",
            CalculadorHuellaVinculacionOtp.Calcular(
                revocacion.AutorizacionOtpId,
                revocacion.Contexto.UsuarioAutorId,
                TipoOperacionOTP.RevocarBeca, "BECA", becaId,
                huellaPayloadOtp));
    }

    private async Task<ReciboConsumoOtp> ConsultarOtpConsumidoAsync(
        Guid autorizacionOtpId, Guid usuarioId, Guid becaId,
        string huellaPayloadOtp, CancellationToken token)
    {
        var estado = await _otp.ConsultarConsumoAsync(
            autorizacionOtpId, usuarioId, TipoOperacionOTP.RevocarBeca,
            "BECA", becaId, huellaPayloadOtp, token);
        if (estado.Estado is EstadoConciliacionOtp.Expirado or EstadoConciliacionOtp.Bloqueado
            && estado.AutorizacionOtpId == autorizacionOtpId
            && estado.ClaveIdempotencia == $"otp-{autorizacionOtpId:N}"
            && estado.HuellaVinculacion == CalculadorHuellaVinculacionOtp.Calcular(
                autorizacionOtpId, usuarioId, TipoOperacionOTP.RevocarBeca, "BECA", becaId, huellaPayloadOtp)
            && estado.ReciboConsumoId is null && estado.FechaConsumoUtc is null)
            throw new OperacionNoPermitidaException(
                estado.Estado == EstadoConciliacionOtp.Expirado ? "OTP_EXPIRADO" : "OTP_BLOQUEADO");
        if (!estado.ConsumoConfirmado)
            throw new DependenciaNoDisponibleException("MS-PLT");
        return ValidarRecibo(estado.Recibo, autorizacionOtpId,
            $"otp-{autorizacionOtpId:N}",
            CalculadorHuellaVinculacionOtp.Calcular(
                autorizacionOtpId, usuarioId, TipoOperacionOTP.RevocarBeca,
                "BECA", becaId, huellaPayloadOtp));
    }

    private static ReciboConsumoOtp ValidarRecibo(
        ReciboConsumoOtp? recibo, Guid autorizacionOtpId,
        string claveIdempotencia, string huellaVinculacion)
    {
        if (recibo is null || recibo.ReciboConsumoId == Guid.Empty
            || recibo.AutorizacionOtpId != autorizacionOtpId
            || recibo.ClaveIdempotencia != claveIdempotencia
            || recibo.HuellaVinculacion != huellaVinculacion)
            throw new DependenciaNoDisponibleException("MS-PLT");
        return recibo;
    }

    private static void ValidarVinculacionPersistida(
        IntencionRevocacionBeca revocacion,
        string huellaPayloadOtp, string huellaVinculacion)
    {
        if ((revocacion.HuellaPayloadOtp is not null
                && revocacion.HuellaPayloadOtp != huellaPayloadOtp)
            || (revocacion.HuellaVinculacion is not null
                && revocacion.HuellaVinculacion != huellaVinculacion)
            || (revocacion.ClaveIdempotencia is not null
                && revocacion.ClaveIdempotencia !=
                    $"otp-{revocacion.AutorizacionOtpId:N}"))
            throw new ConflictoOperacionException(
                "La intención OTP no coincide con la vinculación original.");
    }

    private static string CalcularHuellaPayloadOtp(string payload)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload)));

    private async Task<(Guid? OfertaId, string? ReferenciaJob)> CompletarRevocacionAsync(
        Beca beca, CalendarioDesembolso? calendario,
        IntencionMovimientoFinanciero intencion, CancellationToken token)
    {
        var movimiento = intencion.Movimiento;
        var contexto = intencion.Revocacion!.Contexto;
        await RegistrarOConciliarAsync(movimiento, intencion.Revocacion.OtpConsumido, token);
        Guid? ofertaId = null;
        string? referenciaJob = null;
        if (beca.Oferta?.Estado == EstadoOferta.PendienteRespuesta)
        {
            ofertaId = beca.Oferta.Id;
            referenciaJob = beca.Oferta.ReferenciaJobExpiracionHangfireId;
        }

        beca.Revocar(contexto);
        calendario?.CancelarCuotasFuturasPorRevocacion(beca.Id, beca.Estado, contexto);
        await EncolarEventosAsync(beca, calendario, contexto, "REVOCACION", token, intencion);
        await _intencionesFinancieras.EliminarEnTransaccionAsync(
            movimiento.ClaveIdempotencia, token);
        await _unidadDeTrabajo.GuardarCambiosAsync(token);
        return (ofertaId, referenciaJob);
    }

    private Task<CalendarioDesembolso?> ObtenerCalendarioActualAsync(Beca beca, CancellationToken token)
        => _calendarios.ObtenerPorBecaYPeriodoAsync(beca.Id, beca.PeriodoVigenteActualId, token);

    private async Task EncolarEventosAsync(
        Beca beca, CalendarioDesembolso? calendario,
        Domain.Otorgamiento.ValueObjects.ContextoOperacion contexto,
        string tipoDecision, CancellationToken token, IntencionMovimientoFinanciero? transicion = null)
    {
        foreach (var evento in beca.EventosDominio)
            await _outbox.EncolarAsync(evento, beca.Version, token);
        if (tipoDecision == "REVOCACION")
            await _outbox.EncolarMensajeAsync(
                FabricaEventosAuditoria.CrearFinalizacionPorRevocacion(beca, contexto), token);
        var historial = beca.EventosDominio
            .OfType<HistorialEstadoBecaRegistradoEvento>()
            .LastOrDefault();
        if (historial is not null)
        {
            await _outbox.EncolarMensajeAsync(
                FabricaEventosAuditoria.CrearDecision(
                    tipoDecision, "Beca", beca.Id, historial.EstadoAnterior,
                    historial.EstadoNuevo, historial.MotivoJustificado,
                    beca.Id, beca.ProgramaBecaId, beca.PostulanteEstudianteId,
                    contexto, beca.Version,
                    transicion is null ? _contextoActual.RolAutor : transicion.RolAutor,
                    transicion is null ? _contextoActual.NombreAutor : transicion.NombreAutor,
                    "COORDINADOR_PROGRAMA", "Coordinador de becas", historial.EventId), token);
        }
        if (calendario is not null)
            foreach (var evento in calendario.EventosDominio)
                await _outbox.EncolarAsync(evento, calendario.Version, token);
    }
}
