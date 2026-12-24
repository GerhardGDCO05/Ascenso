using System.Security.Cryptography;
using System.Text;
using Ascenso.Becas.Application.Comun;
using Ascenso.Becas.Application.Despacho;
using Ascenso.Becas.Application.Excepciones;
using Ascenso.Becas.Application.Otorgamiento.Puertos;
using Ascenso.Becas.Application.Otorgamiento.Servicios;
using Ascenso.Becas.Domain.Desembolsos.Agregados;
using Ascenso.Becas.Domain.Enums;
using Ascenso.Becas.Domain.Otorgamiento.Agregados;
using Ascenso.Becas.Domain.Ports;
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

    public async Task<Guid> HandleAsync(
        SuspenderBecaCommand command, CancellationToken cancellationToken = default)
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
            var monto = beca.MontoComprometidoPeriodoActual;
            var calendario = await ObtenerCalendarioActualAsync(beca, token);
            var movimiento = CrearMovimiento(beca,
                TipoMovimientoPresupuestoPrograma.Suspension, monto, version);
            await ExigirSinOtraIntencionFinancieraAsync(
                beca.Id, movimiento.ClaveIdempotencia, token);
            var intencion = await PrepararIntencionAsync(movimiento,
                command, null, token);
            var contexto = intencion.Contexto;
            var suspension = beca.Suspender(command.Tipo, command.Motivo,
                command.RequisitosParaReanudar, command.FechaInicio,
                command.FechaRevision, command.EsIndefinida, contexto);
            calendario?.SuspenderCuotasProgramadas(beca.Id, beca.Estado,
                suspension.Id, null, contexto);

            await _intencionesFinancieras.GuardarAsync(intencion, token);
            await _movimientos.RegistrarAsync(movimiento, token);

            await EncolarEventosAsync(beca, calendario, token);
            await _intencionesFinancieras.EliminarEnTransaccionAsync(
                movimiento.ClaveIdempotencia, token);
            await _unidadDeTrabajo.GuardarCambiosAsync(token);
            suspensionId = suspension.Id;
        }, cancellationToken);
        return suspensionId;
    }

    public async Task<Guid> HandleAsync(
        ReanudarBecaCommand command, CancellationToken cancellationToken = default)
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
            var monto = beca.MontoComprometidoPeriodoActual;
            var calendario = await ObtenerCalendarioActualAsync(beca, token);
            var movimiento = CrearMovimiento(beca,
                TipoMovimientoPresupuestoPrograma.Reanudacion, monto, version);
            await ExigirSinOtraIntencionFinancieraAsync(
                beca.Id, movimiento.ClaveIdempotencia, token);
            var intencion = await PrepararIntencionAsync(movimiento,
                null, command, token);
            var contexto = intencion.Contexto;
            var suspension = beca.Reactivar(contexto);
            calendario?.ReanudarCuotasSuspendidas(beca.Id, beca.Estado,
                suspension.Id, contexto);

            await _intencionesFinancieras.GuardarAsync(intencion, token);
            await _movimientos.RegistrarAsync(movimiento, token);

            await EncolarEventosAsync(beca, calendario, token);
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
                || command.Justificacion.Trim().Length < 10)
                throw new SolicitudInvalidaException("La revocación requiere una justificación suficiente.");

            var version = beca.Version;
            var montoPendiente = beca.MontoComprometidoPeriodoActual;
            var calendario = await ObtenerCalendarioActualAsync(beca, token);
            var movimiento = CrearMovimiento(beca,
                TipoMovimientoPresupuestoPrograma.Revocacion, montoPendiente, version);
            await ExigirSinOtraIntencionFinancieraAsync(
                beca.Id, movimiento.ClaveIdempotencia, token);
            var intencion = await ObtenerOCrearIntencionRevocacionAsync(
                movimiento, command, autorizacionId, token);
            var revocacion = intencion.Revocacion!;
            await _movimientos.AsegurarDisponibleAsync(token);
            if (!revocacion.OtpConsumido)
            {
                var huella = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
                    $"{beca.Id:N}|{command.Justificacion.Trim()}")));
                var resultadoOtp = await _otp.ConsumirAsync(autorizacionId,
                    revocacion.Contexto.UsuarioAutorId, TipoOperacionOTP.RevocarBeca,
                    "BECA", beca.Id, huella, command.CodigoOtp, token);
                if (!resultadoOtp.Consumido)
                {
                    await _intencionesFinancieras.EliminarAsync(
                        movimiento.ClaveIdempotencia, token);
                    throw new OperacionNoPermitidaException(
                        resultadoOtp.CodigoError ?? "OTP_RECHAZADO");
                }

                await _intencionesFinancieras.MarcarOtpConsumidoAsync(
                    movimiento.ClaveIdempotencia, token);
            }

            (ofertaPendienteId, referenciaJob) = await CompletarRevocacionAsync(
                beca, calendario, movimiento, revocacion.Contexto, token);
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
        if (!revocacion.OtpConsumido)
            return;

        Guid? ofertaPendienteId = null;
        string? referenciaJob = null;
        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async token =>
        {
            var beca = await ObtenerBecaBloqueadaAsync(revocacion.BecaId, token);
            if (beca.Estado is not (EstadoBeca.Otorgada or EstadoBeca.Activa or EstadoBeca.Suspendida))
                throw new ConflictoOperacionException(
                    "La beca no admite revocación definitiva en su estado actual.");
            if (string.IsNullOrWhiteSpace(revocacion.Justificacion)
                || revocacion.Justificacion.Trim().Length < 10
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
                beca.MontoComprometidoPeriodoActual, beca.Version);
            if (movimiento != intencion.Movimiento)
                throw new ConflictoOperacionException(
                    "El movimiento financiero no coincide con la intención de revocación.");

            await _movimientos.AsegurarDisponibleAsync(token);
            (ofertaPendienteId, referenciaJob) = await CompletarRevocacionAsync(
                beca, calendario, movimiento, revocacion.Contexto, token);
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
        => new(beca.ProgramaBecaId, beca.Id, beca.PeriodoVigenteActualId,
            beca.Id, tipo, monto,
            $"{tipo.ToString().ToLowerInvariant()}-{beca.Id:N}-{version}");

    private async Task<IntencionMovimientoFinanciero> PrepararIntencionAsync(
        MovimientoPresupuestoPrograma movimiento,
        SuspenderBecaCommand? suspension, ReanudarBecaCommand? reanudacion,
        CancellationToken token)
    {
        var existente = await _intencionesFinancieras.ObtenerAsync(
            movimiento.ClaveIdempotencia, token);
        if (existente is not null)
        {
            if (existente.Movimiento != movimiento
                || existente.Suspension != suspension
                || existente.Reanudacion != reanudacion)
                throw new ConflictoOperacionException(
                    "Existe una operación financiera pendiente distinta para esta versión de la beca.");
            return existente;
        }

        var justificacion = suspension?.Justificacion ?? reanudacion!.Justificacion;
        return new IntencionMovimientoFinanciero(movimiento,
            suspension, reanudacion,
            ContextoAplicacion.Crear(_contextoActual, _reloj, justificacion));
    }

    private async Task ExigirSinOtraIntencionFinancieraAsync(Guid becaId,
        string claveIdempotencia, CancellationToken token)
    {
        var pendientes = await _intencionesFinancieras.ObtenerPorBecaAsync(becaId, token);
        if (pendientes.Any(intencion =>
                intencion.Movimiento.ClaveIdempotencia != claveIdempotencia))
            throw new ConflictoOperacionException(
                "La beca tiene otra coordinación financiera pendiente.");
    }

    private async Task<IntencionMovimientoFinanciero> ObtenerOCrearIntencionRevocacionAsync(
        MovimientoPresupuestoPrograma movimiento,
        RevocarBecaDefinitivamenteCommand command, Guid autorizacionId,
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
                || revocacionExistente.Contexto.UsuarioAutorId != _contextoActual.UsuarioId)
                throw new ConflictoOperacionException(
                    "Existe una intención financiera distinta para esta revocación.");
            return existente;
        }

        var justificacion = command.Justificacion.Trim();
        var contexto = ContextoAplicacion.Crear(_contextoActual, _reloj,
            justificacion, autorizacionOtpId: autorizacionId);
        var intencion = new IntencionMovimientoFinanciero(movimiento, null, null,
            contexto, Revocacion: new IntencionRevocacionBeca(
                command.BecaId, justificacion, autorizacionId, contexto));
        await _intencionesFinancieras.GuardarAsync(intencion, token);
        return intencion;
    }

    private async Task<(Guid? OfertaId, string? ReferenciaJob)> CompletarRevocacionAsync(
        Beca beca, CalendarioDesembolso? calendario,
        MovimientoPresupuestoPrograma movimiento,
        Domain.Otorgamiento.ValueObjects.ContextoOperacion contexto,
        CancellationToken token)
    {
        await _movimientos.RegistrarAsync(movimiento, token);
        Guid? ofertaId = null;
        string? referenciaJob = null;
        if (beca.Oferta?.Estado == EstadoOferta.PendienteRespuesta)
        {
            ofertaId = beca.Oferta.Id;
            referenciaJob = beca.Oferta.ReferenciaJobExpiracionHangfireId;
        }

        beca.Revocar(contexto);
        calendario?.CancelarCuotasFuturasPorRevocacion(beca.Id, beca.Estado, contexto);
        await EncolarEventosAsync(beca, calendario, token);
        await _intencionesFinancieras.EliminarEnTransaccionAsync(
            movimiento.ClaveIdempotencia, token);
        await _unidadDeTrabajo.GuardarCambiosAsync(token);
        return (ofertaId, referenciaJob);
    }

    private Task<CalendarioDesembolso?> ObtenerCalendarioActualAsync(Beca beca, CancellationToken token)
        => _calendarios.ObtenerPorBecaYPeriodoAsync(beca.Id, beca.PeriodoVigenteActualId, token);

    private async Task EncolarEventosAsync(
        Beca beca, CalendarioDesembolso? calendario, CancellationToken token)
    {
        foreach (var evento in beca.EventosDominio)
            await _outbox.EncolarAsync(evento, beca.Version, token);
        if (calendario is not null)
            foreach (var evento in calendario.EventosDominio)
                await _outbox.EncolarAsync(evento, calendario.Version, token);
    }
}
