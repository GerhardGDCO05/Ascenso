using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Ascenso.Becas.Application.Comun;
using Ascenso.Becas.Application.Despacho;
using Ascenso.Becas.Application.Excepciones;
using Ascenso.Becas.Application.IntegracionEventos;
using Ascenso.Becas.Application.Otorgamiento;
using Ascenso.Becas.Application.Otorgamiento.Puertos;
using Ascenso.Becas.Domain.Desembolsos.Agregados;
using Ascenso.Becas.Domain.Desembolsos.Entidades;
using Ascenso.Becas.Domain.Desembolsos.Eventos;
using Ascenso.Becas.Domain.Enums;
using Ascenso.Becas.Domain.Excepciones;
using Ascenso.Becas.Domain.Ports;
using Ascenso.Becas.Domain.Servicios;

namespace Ascenso.Becas.Application.Desembolsos;

public sealed class CasosUsoDesembolso :
    ICommandHandler<ProgramarCalendarioDesembolsoCommand, Guid>,
    ICommandHandler<ActualizarDatosPagoBecarioCommand, Guid>,
    ICommandHandler<RegistrarEjecucionDesembolsoCommand, DesembolsoDto>,
    ICommandHandler<ConfirmarDesembolsoCommand, DesembolsoDto>,
    ICommandHandler<RegistrarIncidenciaDesembolsoCommand, Guid>,
    ICommandHandler<ResolverIncidenciaDesembolsoCommand, DesembolsoDto>,
    ICommandHandler<ReintentarDesembolsoCommand, DesembolsoDto>,
    IQueryHandler<ObtenerCalendarioDesembolsosQuery, IReadOnlyList<CalendarioDesembolsoDto>>,
    IQueryHandler<ObtenerDesembolsosQuery, IReadOnlyList<DesembolsoDto>>
{
    private readonly ICalendarioDesembolsoRepository _calendarios;
    private readonly IDatosPagoBecarioRepository _datosPago;
    private readonly IBecaRepository _becas;
    private readonly IUnitOfWork _unidadDeTrabajo;
    private readonly IContextoOperacionActual _contextoActual;
    private readonly IClock _reloj;
    private readonly ICifradorCuentaBancaria _cifrador;
    private readonly IOtpClient _otp;
    private readonly IOutboxBeca _outbox;
    private readonly IMovimientoPresupuestoPrograma _movimientos;
    private readonly ICuentaInstitucionalPrograma _cuentaInstitucional;
    private readonly IIntencionMovimientoFinancieroStore _intencionesFinancieras;
    private readonly IPlanDesembolsoPrograma _planes;

    public CasosUsoDesembolso(
        ICalendarioDesembolsoRepository calendarios,
        IDatosPagoBecarioRepository datosPago,
        IBecaRepository becas,
        IUnitOfWork unidadDeTrabajo,
        IContextoOperacionActual contextoActual,
        IClock reloj,
        ICifradorCuentaBancaria cifrador,
        IOtpClient otp,
        IOutboxBeca outbox, IMovimientoPresupuestoPrograma movimientos,
        ICuentaInstitucionalPrograma cuentaInstitucional,
        IIntencionMovimientoFinancieroStore intencionesFinancieras,
        IPlanDesembolsoPrograma planes)
    {
        _calendarios = calendarios;
        _datosPago = datosPago;
        _becas = becas;
        _unidadDeTrabajo = unidadDeTrabajo;
        _contextoActual = contextoActual;
        _reloj = reloj;
        _cifrador = cifrador;
        _otp = otp;
        _outbox = outbox;
        _movimientos = movimientos ?? throw new ArgumentNullException(nameof(movimientos));
        _cuentaInstitucional = cuentaInstitucional ?? throw new ArgumentNullException(nameof(cuentaInstitucional));
        _intencionesFinancieras = intencionesFinancieras
            ?? throw new ArgumentNullException(nameof(intencionesFinancieras));
        _planes = planes ?? throw new ArgumentNullException(nameof(planes));
    }

    public async Task<Guid> HandleAsync(ProgramarCalendarioDesembolsoCommand command,
        CancellationToken cancellationToken = default)
    {
        Guid id = default;
        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async token =>
        {
            id = await ProgramarAsync(command, token);
        }, cancellationToken);
        return id;
    }

    private async Task<Guid> ProgramarAsync(ProgramarCalendarioDesembolsoCommand command,
        CancellationToken cancellationToken)
    {
        var beca = await _becas.ObtenerBecaParaActualizarAsync(command.BecaId, cancellationToken)
            ?? throw new RecursoNoEncontradoException("beca", command.BecaId);
        if (beca.Estado != EstadoBeca.Activa || beca.PeriodoVigenteActualId != command.PeriodoAcademicoId)
            throw new ConflictoOperacionException("La beca debe estar activa en el periodo solicitado.");
        await ExigirSinOtraIntencionFinancieraAsync(beca.Id, null, cancellationToken);
        var techoAprobado = beca.Oferta?.MontoOfertaPorPeriodo
            ?? (beca.BecaAnteriorId is not null
                ? beca.MontoComprometidoPeriodoActual : 0m);
        if (techoAprobado <= 0m
            || command.MontoMaximoAprobadoPeriodo > techoAprobado)
            throw new ExcedeOfertaException(beca.Id);
        var disponible = command.MontoMaximoAprobadoPeriodo;
        foreach (var cuota in command.Cuotas)
        {
            if (cuota is null || cuota.Monto <= 0m)
                throw new SolicitudInvalidaException("Cada cuota debe tener un monto positivo.");
            if (cuota.Monto > disponible)
                throw new ExcedeOfertaException(beca.Id);
            disponible -= cuota.Monto;
        }
        if (command.MontoMaximoAprobadoPeriodo != techoAprobado)
            throw new ConflictoOperacionException("El máximo debe coincidir con el monto aprobado del periodo.");
        if (await _calendarios.ObtenerPorBecaYPeriodoAsync(command.BecaId,
            command.PeriodoAcademicoId, cancellationToken) is not null)
            throw new ConflictoOperacionException("Ya existe un calendario para esta beca y periodo.");

        var plan = await _planes.ObtenerAsync(beca.ProgramaBecaId, beca.PeriodoVigenteActualId, cancellationToken)
            ?? throw new DependenciaNoDisponibleException("MS-PRG: plan de desembolsos");
        var contexto = Contexto();
        var calendario = PlanificadorCalendarioInicial.CrearDesdePlan(beca, plan, contexto);
        if (command.Frecuencia != plan.Frecuencia || command.Destinatario != plan.Destinatario
            || command.FechaInicio != plan.FechaInicio || command.FechaFin != plan.FechaFin
            || !command.Cuotas.OrderBy(c => c.NumeroCuota).SequenceEqual(plan.Cuotas.OrderBy(c => c.NumeroCuota)))
            throw new ConflictoOperacionException("El calendario solicitado no coincide con el plan oficial del periodo.");

        await _calendarios.AgregarAsync(calendario, cancellationToken);
        foreach (var cuota in calendario.Desembolsos)
            await _outbox.EncolarAsync(new DesembolsoProgramadoEvento(
                beca.Id, calendario.Id, cuota.Id, contexto.CorrelacionId, contexto.Fecha),
                cancellationToken: cancellationToken);
        await _unidadDeTrabajo.GuardarCambiosAsync(cancellationToken);
        return calendario.Id;
    }

    public async Task<Guid> HandleAsync(ActualizarDatosPagoBecarioCommand command,
        CancellationToken cancellationToken = default)
    {
        var autorizacionId = ExigirAutorizacionOtp();
        Guid nuevoId = Guid.Empty;
        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async token =>
        {
            var beca = await _becas.ObtenerBecaParaActualizarAsync(command.BecaId, token)
                ?? throw new RecursoNoEncontradoException("beca", command.BecaId);
            await ConsumirOtpAsync(autorizacionId, TipoOperacionOTP.ModificarDatosPago, "BECA", command.BecaId,
                CalcularHuellaPayloadOtp($"{command.NombreBanco}|{command.CodigoBanco}|{command.TipoCuenta.ACodigo()}|{command.NumeroCuenta}|{command.DocumentoTitular}"),
                command.CodigoOtp, token);
            var anterior = await _datosPago.ObtenerActivoPorBecaAsync(command.BecaId, token);
            anterior?.Reemplazar(Contexto(autorizacionId));
            if (anterior is not null) await _unidadDeTrabajo.GuardarCambiosAsync(token);

            var nuevo = DatosPagoBecario.Crear(beca.PostulanteEstudianteId, command.BecaId,
                command.NombreBanco, command.CodigoBanco, command.TipoCuenta, command.NumeroCuenta,
                command.DocumentoTitular, autorizacionId, _cifrador, Contexto(autorizacionId));
            await _datosPago.AgregarAsync(nuevo, token);
            await _unidadDeTrabajo.GuardarCambiosAsync(token);
            nuevoId = nuevo.Id;
        }, cancellationToken);
        return nuevoId;
    }

    public async Task<DesembolsoDto> HandleAsync(RegistrarEjecucionDesembolsoCommand command,
        CancellationToken cancellationToken = default)
    {
        DesembolsoDto? resultado = null;
        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async token =>
        {
            var calendario = await ObtenerCalendarioAsync(command.CalendarioId, token);
            var beca = await _becas.ObtenerBecaParaActualizarAsync(calendario.BecaId, token)
                ?? throw new RecursoNoEncontradoException("beca", calendario.BecaId);
            ExigirHabilitacionDesembolso(beca);
            await ExigirSinOtraIntencionFinancieraAsync(beca.Id, null, token);
            string? cuentaCifrada;
            if (command.Destinatario == DestinatarioPago.Becario)
            {
                var cuenta = await _datosPago.ObtenerActivoPorBecaAsync(beca.Id, token);
                if (cuenta is null || cuenta.Id != command.DatosPagoBecarioId)
                    throw new ConflictoOperacionException("Los datos de pago no pertenecen a la cuenta activa de la beca.");
                cuentaCifrada = cuenta.NumeroCuentaCifradoAesGcm;
            }
            else
            {
                if (command.Destinatario != DestinatarioPago.Institucion || command.DatosPagoBecarioId is not null)
                    throw new SolicitudInvalidaException("El pago institucional no admite una cuenta del becario.");
                cuentaCifrada = await _cuentaInstitucional.ObtenerSnapshotCifradoAsync(
                    beca.ProgramaBecaId, beca.PeriodoVigenteActualId,
                    beca.CostoMatriculaReferenciaSnapshotId, token);
                if (string.IsNullOrWhiteSpace(cuentaCifrada))
                    throw new ConfiguracionProgramaNoDisponibleException(
                        beca.ProgramaBecaId,
                        "No está confirmada la cuenta institucional de destino.");
            }
            calendario.RegistrarEjecucion(command.NumeroCuota, command.Monto, command.FechaEjecucion,
                command.Destinatario, command.DatosPagoBecarioId, cuentaCifrada,
                command.MetodoPago, command.ReferenciaBancaria, Contexto());
            await _unidadDeTrabajo.GuardarCambiosAsync(token);
            resultado = Mapear(calendario.ObtenerCuotaVigente(command.NumeroCuota));
        }, cancellationToken);
        return resultado!;
    }

    public async Task<DesembolsoDto> HandleAsync(ConfirmarDesembolsoCommand command,
        CancellationToken cancellationToken = default)
    {
        var autorizacionId = ExigirAutorizacionOtp();
        DesembolsoDto? resultado = null;
        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async token =>
        {
            var calendario = await ObtenerCalendarioAsync(command.CalendarioId, token);
            var beca = await _becas.ObtenerBecaParaActualizarAsync(calendario.BecaId, token)
                ?? throw new RecursoNoEncontradoException("beca", calendario.BecaId);
            ExigirHabilitacionDesembolso(beca);
            var cuota = calendario.ObtenerCuotaVigente(command.NumeroCuota);
            var movimiento = CrearMovimientoConfirmacion(beca, cuota);
            await ExigirSinOtraIntencionFinancieraAsync(
                beca.Id, movimiento.ClaveIdempotencia, token);
            // La compuerta financiera se evalúa antes de crear la intención durable,
            // consumir OTP o mutar cualquier estado de confirmación.
            await _movimientos.AsegurarDisponibleAsync(token);
            var payloadOtp = ConstruirPayloadOtp(cuota);
            var huellaPayloadOtp = CalcularHuellaPayloadOtp(payloadOtp);
            var intencion = await ObtenerOCrearIntencionConfirmacionAsync(
                movimiento, calendario.Id, command.NumeroCuota, autorizacionId,
                cuota.Id, huellaPayloadOtp, token);
            var confirmacion = intencion.ConfirmacionDesembolso!;
            ValidarHuellaPersistida(confirmacion.HuellaPayloadOtp,
                confirmacion.HuellaVinculacion, confirmacion.ClaveIdempotencia,
                huellaPayloadOtp, autorizacionId,
                confirmacion.Contexto.UsuarioAutorId,
                TipoOperacionOTP.ConfirmarDesembolso, "DESEMBOLSO", cuota.Id);
            if (confirmacion.Recibo is not null)
                ValidarReciboOtp(confirmacion.Recibo, autorizacionId,
                    $"otp-{autorizacionId:N}", confirmacion.HuellaVinculacion
                        ?? CalculadorHuellaVinculacionOtp.Calcular(
                            autorizacionId, confirmacion.Contexto.UsuarioAutorId,
                            TipoOperacionOTP.ConfirmarDesembolso, "DESEMBOLSO",
                            cuota.Id, huellaPayloadOtp));
            if (confirmacion.Recibo is null)
            {
                try
                {
                    var recibo = await ConsumirOConsultarOtpAsync(
                        autorizacionId, confirmacion.Contexto.UsuarioAutorId,
                        TipoOperacionOTP.ConfirmarDesembolso, "DESEMBOLSO",
                        cuota.Id, huellaPayloadOtp, movimiento.ClaveIdempotencia,
                        confirmacion.ClaveIdempotencia
                            ?? throw new ConflictoOperacionException(
                                "La intención de OTP no tiene clave de idempotencia."),
                        confirmacion.OtpIntentado || confirmacion.OtpConsumido,
                        command.CodigoOtp, token);
                    await _intencionesFinancieras.GuardarReciboOtpAsync(
                        movimiento.ClaveIdempotencia, recibo, token);
                }
                catch (OperacionNoPermitidaException) when (!confirmacion.OtpConsumido)
                {
                    await _intencionesFinancieras.EliminarAsync(movimiento.ClaveIdempotencia, token);
                    throw;
                }

                await _intencionesFinancieras.MarcarOtpConsumidoAsync(
                    movimiento.ClaveIdempotencia, token);
            }

            await CompletarConfirmacionAsync(calendario, beca, cuota,
                movimiento, confirmacion.Contexto,
                autorizacionId, token);
            await _intencionesFinancieras.EliminarEnTransaccionAsync(
                movimiento.ClaveIdempotencia, token);
            resultado = Mapear(cuota);
        }, cancellationToken);
        return resultado!;
    }

    public async Task ReconciliarConfirmacionDesembolsoAsync(
        IntencionMovimientoFinanciero intencion,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(intencion);
        var confirmacion = intencion.ConfirmacionDesembolso
            ?? throw new ArgumentException("La intención no representa una confirmación.", nameof(intencion));
        if (!confirmacion.OtpConsumido && !confirmacion.OtpIntentado)
            return;

        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async token =>
        {
            var calendario = await ObtenerCalendarioAsync(confirmacion.CalendarioId, token);
            var beca = await _becas.ObtenerBecaParaActualizarAsync(calendario.BecaId, token)
                ?? throw new RecursoNoEncontradoException("beca", calendario.BecaId);
            // La solicitud original pudo terminar mientras el job esperaba el bloqueo.
            var vigente = await _intencionesFinancieras.ObtenerAsync(
                intencion.Movimiento.ClaveIdempotencia, token);
            if (vigente?.ConfirmacionDesembolso is not { } actual
                || actual.AutorizacionOtpId != confirmacion.AutorizacionOtpId
                || vigente.Movimiento != intencion.Movimiento)
                return;
            confirmacion = actual;
            ExigirHabilitacionDesembolso(beca);
            var cuota = calendario.ObtenerCuotaVigente(confirmacion.NumeroCuota);
            var movimiento = CrearMovimientoConfirmacion(beca, cuota);
            if (movimiento != intencion.Movimiento
                || confirmacion.AutorizacionOtpId != confirmacion.Contexto.AutorizacionOtpId)
                throw new ConflictoOperacionException(
                    "La intención financiera no coincide con la confirmación pendiente.");

            var payloadOtp = ConstruirPayloadOtp(cuota);
            var huellaPayloadOtp = CalcularHuellaPayloadOtp(payloadOtp);
            ValidarHuellaPersistida(confirmacion.HuellaPayloadOtp,
                confirmacion.HuellaVinculacion,
                confirmacion.ClaveIdempotencia, huellaPayloadOtp,
                confirmacion.AutorizacionOtpId,
                confirmacion.Contexto.UsuarioAutorId,
                TipoOperacionOTP.ConfirmarDesembolso, "DESEMBOLSO", cuota.Id);
            if (confirmacion.Recibo is not null)
                ValidarReciboOtp(confirmacion.Recibo,
                    confirmacion.AutorizacionOtpId,
                    $"otp-{confirmacion.AutorizacionOtpId:N}",
                    CalculadorHuellaVinculacionOtp.Calcular(
                        confirmacion.AutorizacionOtpId,
                        confirmacion.Contexto.UsuarioAutorId,
                        TipoOperacionOTP.ConfirmarDesembolso, "DESEMBOLSO",
                        cuota.Id, huellaPayloadOtp));

            await _movimientos.AsegurarDisponibleAsync(token);
            if (confirmacion.Recibo is null)
            {
                var recibo = await ConsultarOtpConsumidoAsync(
                    confirmacion.AutorizacionOtpId,
                    confirmacion.Contexto.UsuarioAutorId,
                    TipoOperacionOTP.ConfirmarDesembolso, "DESEMBOLSO",
                    cuota.Id, huellaPayloadOtp,
                    confirmacion.ClaveIdempotencia
                        ?? throw new ConflictoOperacionException(
                            "La intención de OTP no tiene clave de idempotencia."), token);
                if (recibo is null)
                {
                    // Nunca descartar un consumo ya registrado ante evidencia contradictoria.
                    if (confirmacion.OtpConsumido)
                        throw new DependenciaNoDisponibleException("MS-PLT");
                    await _intencionesFinancieras.EliminarEnTransaccionAsync(
                        movimiento.ClaveIdempotencia, token);
                    return;
                }
                await _intencionesFinancieras.GuardarReciboOtpAsync(
                    movimiento.ClaveIdempotencia, recibo, token);
            }

            // Primero se consulta el acuse durable de MS-PRG. Solo si no existe
            // se repite el POST con la misma clave; nunca se crea una operación
            // financiera distinta para recuperar un ACK perdido.
            var acuseMovimiento = await _movimientos.ConsultarAsync(
                movimiento.ProgramaBecaId, movimiento.ClaveIdempotencia, token);
            var movimientoConciliado = acuseMovimiento is not null;
            if (movimientoConciliado)
                acuseMovimiento!.ValidarContra(movimiento);

            await CompletarConfirmacionAsync(calendario, beca, cuota,
                movimiento, confirmacion.Contexto, confirmacion.AutorizacionOtpId, token,
                movimientoConciliado);
            await _intencionesFinancieras.EliminarEnTransaccionAsync(
                movimiento.ClaveIdempotencia, token);
        }, cancellationToken);
    }

    public async Task<Guid> HandleAsync(RegistrarIncidenciaDesembolsoCommand command,
        CancellationToken cancellationToken = default)
    {
        var calendario = await ObtenerCalendarioAsync(command.CalendarioId, cancellationToken);
        var incidencia = calendario.ReportarIncidencia(command.NumeroCuota, command.Estado,
            command.Motivo, command.ObservacionBanco, Contexto());
        var cuota = calendario.ObtenerCuotaVigente(command.NumeroCuota);
        var contexto = Contexto();
        if (command.Estado == EstadoDesembolso.Fallido)
            await _outbox.EncolarAsync(new DesembolsoFallidoEvento(calendario.BecaId,
                calendario.Id, cuota.Id, contexto.CorrelacionId, contexto.Fecha),
                cancellationToken: cancellationToken);
        else
            await _outbox.EncolarAsync(new DesembolsoDevueltoEvento(calendario.BecaId,
                calendario.Id, cuota.Id, contexto.CorrelacionId, contexto.Fecha),
                cancellationToken: cancellationToken);
        await _unidadDeTrabajo.GuardarCambiosAsync(cancellationToken);
        return incidencia.Id;
    }

    public async Task<DesembolsoDto> HandleAsync(ResolverIncidenciaDesembolsoCommand command,
        CancellationToken cancellationToken = default)
    {
        var calendario = await ObtenerCalendarioAsync(command.CalendarioId, cancellationToken);
        calendario.ResolverIncidencia(command.NumeroCuota, command.IncidenciaId, Contexto());
        await _unidadDeTrabajo.GuardarCambiosAsync(cancellationToken);
        return Mapear(calendario.ObtenerCuotaVigente(command.NumeroCuota));
    }

    public async Task<DesembolsoDto> HandleAsync(ReintentarDesembolsoCommand command,
        CancellationToken cancellationToken = default)
    {
        DesembolsoDto? resultado = null;
        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async token =>
        {
            var calendario = await ObtenerCalendarioAsync(command.CalendarioId, token);
            var beca = await _becas.ObtenerBecaParaActualizarAsync(calendario.BecaId, token)
                ?? throw new RecursoNoEncontradoException("beca", calendario.BecaId);
            ExigirHabilitacionDesembolso(beca);
            await ExigirSinOtraIntencionFinancieraAsync(beca.Id, null, token);
            var contexto = Contexto();
            var nuevo = calendario.Reintentar(command.NumeroCuota, contexto);
            await _outbox.EncolarAsync(new DesembolsoReintentadoEvento(calendario.BecaId,
                calendario.Id, nuevo.Id, contexto.CorrelacionId, contexto.Fecha),
                cancellationToken: token);
            await _unidadDeTrabajo.GuardarCambiosAsync(token);
            resultado = Mapear(nuevo);
        }, cancellationToken);
        return resultado!;
    }

    public async Task<IReadOnlyList<CalendarioDesembolsoDto>> HandleAsync(
        ObtenerCalendarioDesembolsosQuery query, CancellationToken cancellationToken = default)
        => (await _calendarios.ObtenerPorBecaAsync(query.BecaId, query.Pagina,
            query.TamanoPagina, cancellationToken))
            .Select(item => new CalendarioDesembolsoDto(item.Id, item.BecaId,
                item.PeriodoAcademicoId, item.Frecuencia.ACodigo(),
                item.DestinatarioPredeterminado.ACodigo(), item.MontoMaximoAprobadoPeriodo,
                item.SumaCuotasProgramadas, item.NumeroCuotas, item.EstadoPlan.ACodigo()))
            .ToArray();

    public async Task<IReadOnlyList<DesembolsoDto>> HandleAsync(
        ObtenerDesembolsosQuery query, CancellationToken cancellationToken = default)
        => (await _calendarios.ObtenerCuotasAsync(query.CalendarioId, query.Pagina,
            query.TamanoPagina, cancellationToken)).Select(Mapear).ToArray();

    private async Task<CalendarioDesembolso> ObtenerCalendarioAsync(
        Guid id, CancellationToken cancellationToken)
        => await _calendarios.ObtenerPorIdAsync(id, cancellationToken)
            ?? throw new RecursoNoEncontradoException("calendario de desembolsos", id);

    private async Task<Domain.Otorgamiento.Agregados.Beca> ObtenerBecaAsync(
        Guid id, CancellationToken cancellationToken)
        => await _becas.ObtenerPorIdAsync(id, cancellationToken)
            ?? throw new RecursoNoEncontradoException("beca", id);

    private async Task<IntencionMovimientoFinanciero> ObtenerOCrearIntencionConfirmacionAsync(
        MovimientoPresupuestoPrograma movimiento, Guid calendarioId, int numeroCuota,
        Guid autorizacionId, Guid cuotaId, string huellaPayloadOtp,
        CancellationToken cancellationToken)
    {
        var existente = await _intencionesFinancieras.ObtenerAsync(
            movimiento.ClaveIdempotencia, cancellationToken);
        if (existente is not null)
        {
            var confirmacion = existente.ConfirmacionDesembolso;
            if (existente.Movimiento != movimiento || confirmacion is null
                || confirmacion.CalendarioId != calendarioId
                || confirmacion.NumeroCuota != numeroCuota
                || confirmacion.AutorizacionOtpId != autorizacionId
                || confirmacion.Contexto.AutorizacionOtpId != autorizacionId
                || confirmacion.Contexto.UsuarioAutorId != _contextoActual.UsuarioId
                || (confirmacion.HuellaPayloadOtp is not null
                    && confirmacion.HuellaPayloadOtp != huellaPayloadOtp))
                throw new ConflictoOperacionException(
                    "Existe una intención de desembolso distinta para esta clave.");
            return existente;
        }

        var contexto = Contexto(autorizacionId);
        var intencion = new IntencionMovimientoFinanciero(movimiento, null, null,
            contexto, ConfirmacionDesembolso: new IntencionConfirmacionDesembolso(
                calendarioId, numeroCuota, autorizacionId, contexto,
                HuellaPayloadOtp: huellaPayloadOtp,
                HuellaVinculacion: CalculadorHuellaVinculacionOtp.Calcular(
                    autorizacionId, contexto.UsuarioAutorId,
                    TipoOperacionOTP.ConfirmarDesembolso, "DESEMBOLSO",
                    cuotaId,
                    huellaPayloadOtp),
                ClaveIdempotencia: $"otp-{autorizacionId:N}"));
        await _intencionesFinancieras.GuardarAsync(intencion, cancellationToken);
        return intencion;
    }

    private async Task<ReciboConsumoOtp> ConsumirOConsultarOtpAsync(
        Guid autorizacionOtpId, Guid usuarioId, TipoOperacionOTP operacion,
        string recursoTipo, Guid recursoId, string huellaPayload,
        string claveIntencion, string claveOtp, bool consumoIntentado, string codigo,
        CancellationToken cancellationToken)
    {
        var vinculacion = CalculadorHuellaVinculacionOtp.Calcular(
            autorizacionOtpId, usuarioId, operacion, recursoTipo,
            recursoId, huellaPayload);
        if (consumoIntentado)
            return await ConsultarOtpConsumidoAsync(autorizacionOtpId, usuarioId,
                operacion, recursoTipo, recursoId, huellaPayload,
                claveOtp, cancellationToken)
                ?? throw new OperacionNoPermitidaException("Se requiere una nueva autorización OTP.");

        await _intencionesFinancieras.MarcarOtpIntentadoAsync(
            claveIntencion, cancellationToken);
        ResultadoConsumoOtp resultado;
        try
        {
            resultado = await _otp.ConsumirAsync(autorizacionOtpId, usuarioId,
                operacion, recursoTipo, recursoId, huellaPayload, codigo,
                cancellationToken);
        }
        catch (DependenciaNoDisponibleException)
        {
            return await ConsultarOtpConsumidoAsync(autorizacionOtpId, usuarioId,
                operacion, recursoTipo, recursoId, huellaPayload,
                claveOtp, cancellationToken)
                ?? throw new OperacionNoPermitidaException("Se requiere una nueva autorización OTP.");
        }

        if (!resultado.Consumido)
            throw new OperacionNoPermitidaException(
                resultado.CodigoError ?? "OTP_RECHAZADO");
        return ValidarReciboOtp(resultado.Recibo, autorizacionOtpId,
            claveOtp, vinculacion);
    }

    // Solo un rechazo definitivo sin consumo y vinculado a esta operación devuelve null.
    private async Task<ReciboConsumoOtp?> ConsultarOtpConsumidoAsync(
        Guid autorizacionOtpId, Guid usuarioId, TipoOperacionOTP operacion,
        string recursoTipo, Guid recursoId, string huellaPayload,
        string claveIdempotencia, CancellationToken cancellationToken)
    {
        var resultado = await _otp.ConsultarConsumoAsync(autorizacionOtpId,
            usuarioId, operacion, recursoTipo, recursoId, huellaPayload,
            cancellationToken);
        var vinculacion = CalculadorHuellaVinculacionOtp.Calcular(
            autorizacionOtpId, usuarioId, operacion, recursoTipo,
            recursoId, huellaPayload);
        if (resultado.Estado is EstadoConciliacionOtp.Expirado or EstadoConciliacionOtp.Bloqueado
            && resultado.AutorizacionOtpId == autorizacionOtpId
            && resultado.ClaveIdempotencia == claveIdempotencia
            && resultado.HuellaVinculacion == vinculacion
            && resultado.ReciboConsumoId is null && resultado.FechaConsumoUtc is null)
            return null;
        if (!resultado.ConsumoConfirmado)
            throw new DependenciaNoDisponibleException("MS-PLT");
        return ValidarReciboOtp(resultado.Recibo, autorizacionOtpId,
            claveIdempotencia, vinculacion);
    }

    private static ReciboConsumoOtp ValidarReciboOtp(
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

    private static void ValidarHuellaPersistida(
        string? huellaPayloadPersistida, string? huellaVinculacionPersistida,
        string? clavePersistida, string huellaPayload, Guid autorizacionOtpId,
        Guid usuarioId, TipoOperacionOTP operacion, string recursoTipo,
        Guid recursoId)
    {
        var vinculacion = CalculadorHuellaVinculacionOtp.Calcular(
            autorizacionOtpId, usuarioId, operacion, recursoTipo,
            recursoId, huellaPayload);
        if (huellaPayloadPersistida is not null
            && huellaPayloadPersistida != huellaPayload)
            throw new ConflictoOperacionException(
                "La intención OTP no coincide con la huella del payload original.");
        if (huellaVinculacionPersistida is not null
            && huellaVinculacionPersistida != vinculacion)
            throw new ConflictoOperacionException(
                "La intención OTP no coincide con la huella de vinculación original.");
        if (clavePersistida is not null
            && clavePersistida != $"otp-{autorizacionOtpId:N}")
            throw new ConflictoOperacionException(
                "La intención OTP no coincide con la clave de idempotencia original.");
    }

    private static string CalcularHuellaPayloadOtp(string payload)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload)));

    private static string ConstruirPayloadOtp(Desembolso cuota)
    {
        var monto = cuota.MontoEjecutado?.ToString(
            "0.############################", CultureInfo.InvariantCulture);
        return FormattableString.Invariant(
            $"{cuota.Id:N}|{monto}|{cuota.ReferenciaBancaria}");
    }

    private async Task ConsumirOtpAsync(Guid autorizacionOtpId, TipoOperacionOTP operacion,
        string recursoTipo, Guid recursoId, string huellaPayload, string codigo,
        CancellationToken cancellationToken)
    {
        var resultado = await _otp.ConsumirAsync(autorizacionOtpId,
            _contextoActual.UsuarioId ?? throw new OperacionNoPermitidaException(
                "Falta el usuario autenticado."), operacion, recursoTipo, recursoId,
            huellaPayload, codigo, cancellationToken);
        if (!resultado.Consumido)
            throw new OperacionNoPermitidaException(
                resultado.CodigoError ?? "OTP_RECHAZADO");
        if (resultado.Recibo is null)
            throw new DependenciaNoDisponibleException("MS-PLT");
    }

    private async Task ExigirSinOtraIntencionFinancieraAsync(Guid becaId,
        string? claveIdempotencia, CancellationToken cancellationToken)
    {
        var pendientes = await _intencionesFinancieras.ObtenerPorBecaAsync(
            becaId, cancellationToken);
        if (pendientes.Any(intencion =>
                intencion.Movimiento.ClaveIdempotencia != claveIdempotencia)
            || await _intencionesFinancieras.TieneRevocacionAcademicaPendienteAsync(becaId, cancellationToken))
            throw new ConflictoOperacionException(
                "La beca tiene otra coordinación financiera pendiente.");
    }

    private async Task CompletarConfirmacionAsync(CalendarioDesembolso calendario,
        Domain.Otorgamiento.Agregados.Beca beca, Desembolso cuota,
        MovimientoPresupuestoPrograma movimiento,
        Domain.Otorgamiento.ValueObjects.ContextoOperacion contexto,
        Guid autorizacionId, CancellationToken cancellationToken,
        bool movimientoYaConciliado = false)
    {
        if (!movimientoYaConciliado)
            await _movimientos.RegistrarAsync(movimiento, cancellationToken);
        calendario.Confirmar(cuota.NumeroCuota, autorizacionId, contexto);
        beca.RegistrarDesembolsoConfirmado(
            cuota.MontoEjecutado ?? throw new InvalidOperationException("Falta el monto ejecutado."),
            contexto);
        var eventoConfirmado = new DesembolsoConfirmadoConOtpEvento(
            beca.Id, calendario.Id, cuota.Id, contexto.CorrelacionId, contexto.Fecha);
        await _outbox.EncolarAsync(eventoConfirmado, cancellationToken: cancellationToken);
        await _outbox.EncolarMensajeAsync(
            FabricaEventosAuditoria.CrearHechoReportable(
                "DESEMBOLSO_CONFIRMADO", beca.ProgramaBecaId,
                beca.PeriodoVigenteActualId, beca.Id,
                beca.PostulanteEstudianteId, contexto, beca.Version,
                eventoConfirmado.EventId, monto: movimiento.Monto,
                moneda: beca.CoberturaAplicada.Moneda), cancellationToken);
        await _unidadDeTrabajo.GuardarCambiosAsync(cancellationToken);
    }

    private static MovimientoPresupuestoPrograma CrearMovimientoConfirmacion(
        Domain.Otorgamiento.Agregados.Beca beca, Desembolso cuota)
        => new(beca.ProgramaBecaId, beca.Id, beca.PeriodoVigenteActualId,
            cuota.Id, TipoMovimientoPresupuestoPrograma.DesembolsoConfirmado,
            cuota.MontoEjecutado ?? throw new InvalidOperationException("Falta el monto ejecutado."),
            $"desembolso-confirmado-{cuota.Id:N}");

    private static void ExigirHabilitacionDesembolso(
        Domain.Otorgamiento.Agregados.Beca beca)
    {
        try
        {
            beca.ExigirHabilitacionDesembolso();
        }
        catch (InvalidOperationException error)
        {
            throw new ConflictoOperacionException(error.Message);
        }
    }

    private Domain.Otorgamiento.ValueObjects.ContextoOperacion Contexto(Guid? otpId = null)
        => ContextoAplicacion.Crear(_contextoActual, _reloj, autorizacionOtpId: otpId);

    private Guid ExigirAutorizacionOtp()
        => _contextoActual.AutorizacionOtpId is { } id && id != Guid.Empty
            ? id
            : throw new OperacionNoPermitidaException("Falta la autorización OTP de la operación.");

    private static DesembolsoDto Mapear(Desembolso item)
        => new(item.Id, item.CalendarioDesembolsoId, item.NumeroCuota,
            item.MontoProgramado, item.MontoEjecutado, item.FechaProgramada,
            item.Estado.ACodigo(), item.EsVigente, item.DesembolsoOrigenReintentoId);
}
