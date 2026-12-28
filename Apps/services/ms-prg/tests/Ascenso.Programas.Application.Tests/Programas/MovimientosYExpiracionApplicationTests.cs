using Ascenso.Programas.Application.Convocatorias.Abstracciones;
using Ascenso.Programas.Application.Donantes.Abstracciones;
using Ascenso.Programas.Application.Programas.Abstracciones;
using Ascenso.Programas.Application.Programas.Comandos.ExpirarReservasPendientes;
using Ascenso.Programas.Application.Programas.Comandos.RegistrarMovimientoPresupuestoInterno;
using Ascenso.Programas.Application.Programas.Consultas.ObtenerBalancePrograma;
using Ascenso.Programas.Application.Programas.Consultas.ObtenerMovimientoPresupuestoPorClave;
using Ascenso.Programas.Application.Programas.DTOs;
using Ascenso.Programas.Application.Programas.EventosIntegracion;
using Ascenso.Programas.Domain.Enums;
using Ascenso.Programas.Domain.Excepciones;
using Ascenso.Programas.Domain.Interfaces;
using Ascenso.Programas.Domain.Programas.Agregados;
using Ascenso.Programas.Domain.Programas.ObjetosValor;
using FluentAssertions;
using FluentValidation;
using NSubstitute;

namespace Ascenso.Programas.Application.Tests.Programas;

public sealed class MovimientosYExpiracionApplicationTests
{
    private static readonly Guid _actorId = Guid.Parse("01966000-0000-7000-8000-000000000201");
    private static readonly Guid _donanteId = Guid.Parse("01966000-0000-7000-8000-000000000202");
    private static readonly Guid _becaId = Guid.Parse("01966000-0000-7000-8000-000000000203");
    private static readonly Guid _periodoId = Guid.Parse("01966000-0000-7000-8000-000000000204");
    private static readonly DateTimeOffset _ahoraFijo = new(2026, 7, 1, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Debe_ValidarLongitudMaxima200YRechazarCaracteresDeControlEnIdempotencyKey()
    {
        var clave200 = new string('k', 200);
        HuellaIdempotencia.NormalizarClave(clave200).Should().Be(clave200);

        var clave201 = new string('k', 201);
        var accionExcede = () => HuellaIdempotencia.NormalizarClave(clave201);
        accionExcede.Should().Throw<IdempotencyKeyRequeridaException>()
            .Which.Codigo.Should().Be("IDEMPOTENCY_KEY_REQUERIDA");

        var accionControl = () => HuellaIdempotencia.NormalizarClave("clave-con-\n-salto");
        accionControl.Should().Throw<IdempotencyKeyRequeridaException>()
            .Which.Codigo.Should().Be("IDEMPOTENCY_KEY_REQUERIDA");
    }

    [Fact]
    public async Task Debe_RegistrarLos4TiposDeMovimiento_ReplayIdempotenteYConflictoDeHuella()
    {
        var programa = CrearProgramaConBecaActiva(5000.00m);
        var repository = Substitute.For<IProgramaBecaRepository>();
        var unitOfWork = Substitute.For<IUnitOfWork>();
        var store = new IdempotenciaStoreEnMemoria();
        var reloj = new RelojFijo(_ahoraFijo);
        var validator = new RegistrarMovimientoPresupuestoInternoCommandValidator();

        repository.ObtenerPorIdAsync(programa.Id, Arg.Any<CancellationToken>()).Returns(programa);
        repository.BecaEstaSuspendidaEnProgramaAsync(programa.Id, _becaId, Arg.Any<CancellationToken>())
            .Returns(true);

        var handler = new RegistrarMovimientoPresupuestoInternoCommandHandler(
            repository, store, unitOfWork, reloj, validator);

        // 1. Desembolso confirmado con clave de 200 caracteres
        var claveDesembolso = new string('d', 200);
        var refDesembolso = Guid.NewGuid();
        var cmdDesembolso = new RegistrarMovimientoPresupuestoInternoCommand(
            programa.Id, claveDesembolso, _becaId, _periodoId, refDesembolso, "DESEMBOLSO_CONFIRMADO", 1000.00m, _actorId);

        var res1 = await handler.HandleAsync(cmdDesembolso);
        res1.EsReintento.Should().BeFalse();
        res1.Datos.Estado.Should().Be("REGISTRADO");
        res1.Datos.ReferenciaId.Should().Be(refDesembolso);
        res1.Datos.ClaveIdempotencia.Should().Be(claveDesembolso);
        res1.Datos.HuellaPayload.Should().NotBeNullOrWhiteSpace();
        res1.Datos.HuellaPayload!.Length.Should().Be(64);

        // Replay idéntico
        var replay = await handler.HandleAsync(cmdDesembolso);
        replay.EsReintento.Should().BeTrue();
        replay.Datos.Should().Be(res1.Datos);
        replay.Datos.HuellaPayload.Should().Be(res1.Datos.HuellaPayload);

        // Conflicto de huella (mismo key, distinto monto)
        var cmdConflicto = cmdDesembolso with { Monto = 999.00m };
        var accionConflicto = () => handler.HandleAsync(cmdConflicto);
        await accionConflicto.Should().ThrowAsync<IdempotencyKeyConflictoException>();

        // 2. Suspensión
        var resSusp = await handler.HandleAsync(new RegistrarMovimientoPresupuestoInternoCommand(
            programa.Id, "susp-1", _becaId, _periodoId, Guid.NewGuid(), "SUSPENSION", 4000.00m, _actorId));
        resSusp.Datos.Estado.Should().Be("REGISTRADO");
        programa.ComprometidoBecasSuspendidas.Should().Be(4000.00m);
        programa.CuposSuspendidos.Should().Be(1);

        // 3. Reanudación y nueva suspensión
        var resRean = await handler.HandleAsync(new RegistrarMovimientoPresupuestoInternoCommand(
            programa.Id, "rean-1", _becaId, _periodoId, Guid.NewGuid(), "REANUDACION", 4000.00m, _actorId));
        resRean.Datos.Estado.Should().Be("REGISTRADO");
        await handler.HandleAsync(new RegistrarMovimientoPresupuestoInternoCommand(
            programa.Id, "susp-2", _becaId, _periodoId, Guid.NewGuid(), "SUSPENSION", 4000.00m, _actorId));

        // 4. Revocación desde bolsa suspendida (determinada por el repositorio)
        var resRev = await handler.HandleAsync(new RegistrarMovimientoPresupuestoInternoCommand(
            programa.Id, "rev-1", _becaId, _periodoId, Guid.NewGuid(), "REVOCACION", 4000.00m, _actorId));
        resRev.Datos.Estado.Should().Be("REGISTRADO");
        programa.ComprometidoBecasSuspendidas.Should().Be(0.00m);
        programa.CuposSuspendidos.Should().Be(0);
        programa.PresupuestoEjecutado.Should().Be(1000.00m);

        await unitOfWork.Received(5).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Debe_RechazarDesembolsoConMontoCeroOTipoDesconocido()
    {
        var repository = Substitute.For<IProgramaBecaRepository>();
        var handler = new RegistrarMovimientoPresupuestoInternoCommandHandler(
            repository,
            new IdempotenciaStoreEnMemoria(),
            Substitute.For<IUnitOfWork>(),
            new RelojFijo(_ahoraFijo),
            new RegistrarMovimientoPresupuestoInternoCommandValidator());

        var cmdCero = new RegistrarMovimientoPresupuestoInternoCommand(
            Guid.NewGuid(), "k1", _becaId, _periodoId, Guid.NewGuid(), "DESEMBOLSO_CONFIRMADO", 0.00m, _actorId);
        await FluentActions.Invoking(() => handler.HandleAsync(cmdCero))
            .Should().ThrowAsync<ValidationException>()
            .Where(ex => ex.Errors.Any(e => e.ErrorCode == "VALIDACION_INVALIDA"));

        var cmdTipo = new RegistrarMovimientoPresupuestoInternoCommand(
            Guid.NewGuid(), "k2", _becaId, _periodoId, Guid.NewGuid(), "DESCONOCIDO", 100.00m, _actorId);
        await FluentActions.Invoking(() => handler.HandleAsync(cmdTipo))
            .Should().ThrowAsync<ValidationException>()
            .Where(ex => ex.Errors.Any(e => e.ErrorCode == "VALIDACION_INVALIDA"));
    }

    [Fact]
    public async Task Debe_ConsultarMovimientoPorClave_CompletarHuellaFallback_YValidar400Y404()
    {
        var programaId = Guid.NewGuid();
        var otroProgramaId = Guid.NewGuid();
        var movimientoId = Guid.NewGuid();
        var referenciaId = Guid.NewGuid();
        const string clave = "mov-reconciliacion-1";
        var huellaPersistida = new string('a', 64);

        var store = Substitute.For<IIdempotenciaOperacionStore>();
        var reader = Substitute.For<IProgramaInternoReader>();

        // Registro histórico sin HuellaPayload en el DTO deserializado -> debe completarse desde lectura.HuellaPayload
        store.ObtenerAsync<MovimientoPresupuestoInternoAcuseDto>(
                clave,
                RegistrarMovimientoPresupuestoInternoCommandHandler.OperacionIdempotencia,
                Arg.Any<CancellationToken>())
            .Returns(new RegistroIdempotenciaLectura<MovimientoPresupuestoInternoAcuseDto>(
                new MovimientoPresupuestoInternoAcuseDto(movimientoId, referenciaId, clave, "REGISTRADO", null),
                huellaPersistida,
                200,
                _ahoraFijo));

        reader.ExisteMovimientoEnProgramaAsync(programaId, movimientoId, Arg.Any<CancellationToken>())
            .Returns(true);
        reader.ExisteMovimientoEnProgramaAsync(otroProgramaId, movimientoId, Arg.Any<CancellationToken>())
            .Returns(false);

        var handler = new ObtenerMovimientoPresupuestoPorClaveQueryHandler(store, reader);

        var acuse = await handler.HandleAsync(new ObtenerMovimientoPresupuestoPorClaveQuery(programaId, clave));
        acuse.MovimientoId.Should().Be(movimientoId);
        acuse.ReferenciaId.Should().Be(referenciaId);
        acuse.ClaveIdempotencia.Should().Be(clave);
        acuse.Estado.Should().Be("REGISTRADO");
        acuse.HuellaPayload.Should().Be(huellaPersistida);

        // Otro programa -> 404 MOVIMIENTO_PRESUPUESTO_NO_ENCONTRADO
        await FluentActions.Invoking(() =>
                handler.HandleAsync(new ObtenerMovimientoPresupuestoPorClaveQuery(otroProgramaId, clave)))
            .Should().ThrowAsync<MovimientoPresupuestoNoEncontradoException>()
            .Where(ex => ex.EstadoHttp == 404 && ex.Codigo == "MOVIMIENTO_PRESUPUESTO_NO_ENCONTRADO");

        // Clave inexistente -> 404 MOVIMIENTO_PRESUPUESTO_NO_ENCONTRADO
        await FluentActions.Invoking(() =>
                handler.HandleAsync(new ObtenerMovimientoPresupuestoPorClaveQuery(programaId, "clave-inexistente")))
            .Should().ThrowAsync<MovimientoPresupuestoNoEncontradoException>()
            .Where(ex => ex.EstadoHttp == 404 && ex.Codigo == "MOVIMIENTO_PRESUPUESTO_NO_ENCONTRADO");

        // Programa vacío -> 400 ArgumentException
        await FluentActions.Invoking(() =>
                handler.HandleAsync(new ObtenerMovimientoPresupuestoPorClaveQuery(Guid.Empty, clave)))
            .Should().ThrowAsync<ArgumentException>();

        // Clave > 200 -> 400 IDEMPOTENCY_KEY_REQUERIDA
        await FluentActions.Invoking(() =>
                handler.HandleAsync(new ObtenerMovimientoPresupuestoPorClaveQuery(programaId, new string('x', 201))))
            .Should().ThrowAsync<IdempotencyKeyRequeridaException>()
            .Where(ex => ex.EstadoHttp == 400 && ex.Codigo == "IDEMPOTENCY_KEY_REQUERIDA");
    }

    [Fact]
    public async Task Debe_MapearBalanceConCamposAditivosSinAlterarCamposExistentes()
    {
        var programa = CrearProgramaConBecaActiva(2000.00m);
        programa.RegistrarSuspensionBeca(_becaId, Guid.NewGuid(), _periodoId.ToString("D"), 1200.00m, _actorId, _ahoraFijo);

        var repository = Substitute.For<IProgramaBecaRepository>();
        repository.ObtenerPorIdAsync(programa.Id, Arg.Any<CancellationToken>()).Returns(programa);
        var handler = new ObtenerBalanceProgramaQueryHandler(repository);

        var balance = await handler.HandleAsync(new ObtenerBalanceProgramaQuery(programa.Id));

        balance.ProgramaBecaId.Should().Be(programa.Id);
        balance.PresupuestoTotalAsignado.Should().Be(10000.00m);
        balance.PresupuestoReservado.Should().Be(0.00m);
        balance.PresupuestoEjecutado.Should().Be(0.00m);
        balance.PresupuestoDisponible.Should().Be(8000.00m);
        balance.CupoTotal.Should().Be(4);
        balance.CuposReservados.Should().Be(0);
        balance.CuposOcupados.Should().Be(0);
        balance.CuposDisponibles.Should().Be(3);
        balance.ComprometidoBecasActivas.Should().Be(800.00m);
        balance.ComprometidoBecasSuspendidas.Should().Be(1200.00m);
        balance.CuposSuspendidos.Should().Be(1);
    }

    [Fact]
    public async Task Debe_ExpirarReservasVencidasYOmitirAquellasQuePerdieronCarrera()
    {
        var reserva1 = Guid.NewGuid();
        var reserva2 = Guid.NewGuid();
        var programaId = Guid.NewGuid();

        var repository = Substitute.For<IProgramaBecaRepository>();
        var publisher = Substitute.For<IIntegrationEventPublisher>();
        repository.ObtenerReservasPendientesVencidasAsync(_ahoraFijo, 100, Arg.Any<CancellationToken>())
            .Returns([(reserva1, programaId), (reserva2, programaId)]);

        repository.ExpirarReservaPendienteAtomicaAsync(
                programaId,
                reserva1,
                _ahoraFijo,
                ExpirarReservasPendientesCommand.UsuarioSistemaPorDefecto,
                Arg.Any<Guid>(),
                Arg.Any<Func<ResultadoExpiracionReserva, CancellationToken, Task>>(),
                Arg.Any<CancellationToken>())
            .Returns<Task<ResultadoExpiracionReserva?>>(async callInfo =>
            {
                var resultado = new ResultadoExpiracionReserva(
                    Guid.NewGuid(),
                    programaId,
                    reserva1,
                    Guid.NewGuid(),
                    _periodoId.ToString("D"),
                    1000.00m,
                    "EXPIRACION_AUTOMATICA_TTL",
                    9000.00m,
                    3,
                    callInfo.ArgAt<Guid>(4),
                    _ahoraFijo);
                var callback = callInfo.ArgAt<Func<ResultadoExpiracionReserva, CancellationToken, Task>>(5);
                await callback(resultado, callInfo.ArgAt<CancellationToken>(6));
                return resultado;
            });

        // reserva2 ya fue confirmada/liberada por otro flujo
        repository.ExpirarReservaPendienteAtomicaAsync(
                programaId,
                reserva2,
                _ahoraFijo,
                ExpirarReservasPendientesCommand.UsuarioSistemaPorDefecto,
                Arg.Any<Guid>(),
                Arg.Any<Func<ResultadoExpiracionReserva, CancellationToken, Task>>(),
                Arg.Any<CancellationToken>())
            .Returns((ResultadoExpiracionReserva?)null);

        var handler = new ExpirarReservasPendientesCommandHandler(
            repository,
            new RelojFijo(_ahoraFijo),
            publisher);

        var expiradas = await handler.HandleAsync(
            new ExpirarReservasPendientesCommand(ExpirarReservasPendientesCommand.UsuarioSistemaPorDefecto));

        expiradas.Should().Be(1);
        await publisher.Received(1).PublicarAsync(
            Arg.Is<ReservaPresupuestoLiberada>(e => e.ReservaId == reserva1 && e.Motivo == "EXPIRACION_AUTOMATICA_TTL"),
            Arg.Any<CancellationToken>());
    }

    private static ProgramaBeca CrearProgramaConBecaActiva(decimal montoBeca)
    {
        var programa = ProgramaBeca.Crear(
            "BECA-APP",
            "Programa Aplicación",
            "Pruebas de aplicación",
            new PoliticaCobertura(ModalidadCobertura.Total, 100.00m, 0.00m, "USD"),
            4,
            8,
            _periodoId.ToString("D"),
            new DateOnly(2026, 1, 1),
            new DateOnly(2026, 12, 31),
            false,
            true,
            null,
            _actorId,
            _ahoraFijo);

        programa.AsignarFondoDonante(_donanteId, _periodoId.ToString("D"), 10000.00m, _actorId, _ahoraFijo);
        programa.ConfigurarElegibilidadYPermanencia(
            new CriteriosElegibilidadPrograma(15.00m, 17, 25, 1200.00m, [Guid.NewGuid()], [Guid.NewGuid()]),
            new CondicionesPermanencia(14.00m, 4, 1, 10, FrecuenciaReporteAcademico.Semestral, ConsecuenciaIncumplimiento.Suspension, 0.50m, 2, true),
            todasLasUniversidadesTienenConvenioVigente: true,
            todasLasCarrerasSonElegibles: true,
            _actorId,
            _ahoraFijo);
        programa.Activar(_actorId, _ahoraFijo);

        var (res, _, _) = programa.ReservarPresupuesto(
            Guid.NewGuid(), _periodoId.ToString("D"), montoBeca, "Reserva inicial", _actorId, _ahoraFijo);
        programa.ConfirmarReservaInterna(res.Id, _actorId, _ahoraFijo);
        programa.ActivarReservaInterna(res.Id, _actorId, _ahoraFijo);
        return programa;
    }

    private sealed class RelojFijo(DateTimeOffset ahora) : IRelojConvocatorias
    {
        public DateTimeOffset Ahora { get; } = ahora;
    }

    private sealed class IdempotenciaStoreEnMemoria : IIdempotenciaOperacionStore
    {
        private readonly Dictionary<(string Clave, string Operacion), (string Huella, object Respuesta)> _registros = [];

        public async Task<ResultadoIdempotente<TResponse>> EjecutarAsync<TResponse>(
            string claveIdempotencia,
            string operacion,
            string huellaPayload,
            int estadoHttpExito,
            Func<CancellationToken, Task<TResponse>> ejecutarOperacionAsync,
            CancellationToken cancellationToken = default)
            where TResponse : class
        {
            if (_registros.TryGetValue((claveIdempotencia, operacion), out var existente))
            {
                if (!string.Equals(existente.Huella, huellaPayload, StringComparison.Ordinal))
                {
                    throw new IdempotencyKeyConflictoException(claveIdempotencia, operacion);
                }

                return new ResultadoIdempotente<TResponse>((TResponse)existente.Respuesta, 200, EsReintento: true);
            }

            var respuesta = await ejecutarOperacionAsync(cancellationToken);
            _registros[(claveIdempotencia, operacion)] = (huellaPayload, respuesta);
            return new ResultadoIdempotente<TResponse>(respuesta, estadoHttpExito, EsReintento: false);
        }

        public Task<RegistroIdempotenciaLectura<TResponse>?> ObtenerAsync<TResponse>(
            string claveIdempotencia,
            string operacion,
            CancellationToken cancellationToken = default)
            where TResponse : class
        {
            if (!_registros.TryGetValue((claveIdempotencia, operacion), out var existente))
            {
                return Task.FromResult<RegistroIdempotenciaLectura<TResponse>?>(null);
            }

            return Task.FromResult<RegistroIdempotenciaLectura<TResponse>?>(
                new RegistroIdempotenciaLectura<TResponse>(
                    (TResponse)existente.Respuesta,
                    existente.Huella,
                    200,
                    _ahoraFijo));
        }
    }
}
