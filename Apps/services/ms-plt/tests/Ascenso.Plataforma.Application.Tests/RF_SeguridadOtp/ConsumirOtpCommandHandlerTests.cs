using Ascenso.Plataforma.Application.Auditoria.Interfaces;
using Ascenso.Plataforma.Application.SeguridadOtp.Comandos.ConsumirOtp;
using Ascenso.Plataforma.Application.SeguridadOtp.Interfaces;
using Ascenso.Plataforma.Application.Tests.RF_SeguridadOtp.ObjectMothers;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Interfaces;
using Ascenso.Plataforma.Domain.SeguridadOtp.Agregados;
using Ascenso.Plataforma.Domain.SeguridadOtp.Enums;
using Ascenso.Plataforma.Domain.SeguridadOtp.Eventos;
using FluentAssertions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Ascenso.Plataforma.Application.Tests.RF_SeguridadOtp;

// RN-PLT-03: Consumo interno atómico e idempotente de OTP, persistencia sin rollback de fallos/bloqueos y EventoSeguridadOTP.
public sealed class ConsumirOtpCommandHandlerTests
{
    private static ConsumirOtpCommandHandler CrearSut(
        IAutorizacionOtpRepository? repo = null,
        IProveedorCodigoOtp? proveedorCodigo = null,
        IUnitOfWork? unitOfWork = null,
        IPublicadorEventosPlataforma? publicadorEventos = null,
        IRegistradorFalloAuditoria? registradorFallos = null,
        TimeProvider? reloj = null)
        => new(
            repo ?? Substitute.For<IAutorizacionOtpRepository>(),
            proveedorCodigo ?? Substitute.For<IProveedorCodigoOtp>(),
            unitOfWork ?? OtpAplicacionMother.CrearUnitOfWorkTransaccional(),
            publicadorEventos ?? Substitute.For<IPublicadorEventosPlataforma>(),
            registradorFallos ?? Substitute.For<IRegistradorFalloAuditoria>(),
            new ConsumirOtpCommandValidator(),
            reloj ?? new FakeTimeProviderOtp(OtpAplicacionMother.FechaBaseUtc.AddMinutes(1)));

    // RN-PLT-03: Consumo válido marca CONSUMIDA, guarda cambios y devuelve recibo verificable (normalizando recursoTipo y huellaPayload).
    [Fact]
    public async Task ConsumirOtp_ConCodigoYVinculacionValidos_ConsumeYRetornaReciboVerificable()
    {
        // Arrange
        var autorizacion = OtpAplicacionMother.CrearAutorizacionPendiente();
        var repo = Substitute.For<IAutorizacionOtpRepository>();
        repo.ObtenerPorClaveIdempotenciaAsync(OtpAplicacionMother.ClaveIdempotenciaDefecto, Arg.Any<CancellationToken>())
            .Returns((AutorizacionOTP?)null);
        repo.ObtenerPorIdConBloqueoAsync(autorizacion.Id, Arg.Any<CancellationToken>())
            .Returns(autorizacion);
        var proveedor = Substitute.For<IProveedorCodigoOtp>();
        proveedor.VerificarCodigo(OtpAplicacionMother.CodigoPlanoDefecto, autorizacion.CodigoHash).Returns(true);
        var uow = OtpAplicacionMother.CrearUnitOfWorkTransaccional();
        var instanteConsumo = OtpAplicacionMother.FechaBaseUtc.AddMinutes(1);
        var sut = CrearSut(repo: repo, proveedorCodigo: proveedor, unitOfWork: uow, reloj: new FakeTimeProviderOtp(instanteConsumo));

        var comando = OtpAplicacionMother.CrearComandoConsumir(
            recursoTipo: " desembolso ",
            huellaPayload: " abcdef0123456789 ");

        // Act
        var respuesta = await sut.EjecutarAsync(comando, CancellationToken.None);

        // Assert
        respuesta.Consumido.Should().BeTrue();
        respuesta.ReciboConsumoId.Should().NotBeEmpty();
        respuesta.AutorizacionOtpId.Should().Be(autorizacion.Id);
        respuesta.ClaveIdempotencia.Should().Be(OtpAplicacionMother.ClaveIdempotenciaDefecto);
        respuesta.HuellaVinculacion.Should().Be(autorizacion.HuellaVinculacion);
        respuesta.FechaConsumoUtc.Should().Be(instanteConsumo);
        autorizacion.Estado.Should().Be(EstadoOtp.Consumida);
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // RN-PLT-03: Reintento idempotente con misma Idempotency-Key y misma huella devuelve exactamente el mismo recibo sin volver a consumir.
    [Fact]
    public async Task ConsumirOtp_ConMismaClaveIdempotenciaYMismaHuella_RetornaMismoReciboIdempotentemente()
    {
        // Arrange
        var reciboOriginal = Guid.Parse("01950000-0000-7000-8000-000000008801");
        var consumida = OtpAplicacionMother.CrearAutorizacionConsumida(reciboId: reciboOriginal);
        var repo = Substitute.For<IAutorizacionOtpRepository>();
        repo.ObtenerPorClaveIdempotenciaAsync(OtpAplicacionMother.ClaveIdempotenciaDefecto, Arg.Any<CancellationToken>())
            .Returns(consumida);
        var uow = OtpAplicacionMother.CrearUnitOfWorkTransaccional();
        var sut = CrearSut(repo: repo, unitOfWork: uow);

        // Act
        var respuesta = await sut.EjecutarAsync(OtpAplicacionMother.CrearComandoConsumir(), CancellationToken.None);

        // Assert
        respuesta.Consumido.Should().BeTrue();
        respuesta.ReciboConsumoId.Should().Be(reciboOriginal);
        respuesta.FechaConsumoUtc.Should().Be(consumida.FechaConsumo!.Value);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // RN-PLT-03: Reutilizar la misma Idempotency-Key con distinta tupla de vinculación devuelve 409 OTP_IDEMPOTENCIA_CONFLICTO.
    [Fact]
    public async Task ConsumirOtp_ConMismaClaveIdempotenciaYDistintaHuella_LanzaConflictoIdempotencia409()
    {
        // Arrange
        var consumida = OtpAplicacionMother.CrearAutorizacionConsumida();
        var repo = Substitute.For<IAutorizacionOtpRepository>();
        repo.ObtenerPorClaveIdempotenciaAsync(OtpAplicacionMother.ClaveIdempotenciaDefecto, Arg.Any<CancellationToken>())
            .Returns(consumida);
        var sut = CrearSut(repo: repo);
        var comandoConOtraHuella = OtpAplicacionMother.CrearComandoConsumir(huellaPayload: "DISTINTA9999");

        // Act
        var accion = () => sut.EjecutarAsync(comandoConOtraHuella, CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<OtpIdempotenciaConflictoException>()
            .Where(ex => ex.EstadoHttp == 409 && ex.Codigo == OtpIdempotenciaConflictoException.CodigoError);
    }

    // RN-PLT-03: Intentar consumir un OTP ya consumido con otra clave de idempotencia devuelve 409 OTP_YA_CONSUMIDO.
    [Fact]
    public async Task ConsumirOtp_CuandoYaFueConsumidoConOtraClave_LanzaOtpYaConsumido409()
    {
        // Arrange
        var consumida = OtpAplicacionMother.CrearAutorizacionConsumida(claveIdempotencia: "clave-original");
        var repo = Substitute.For<IAutorizacionOtpRepository>();
        repo.ObtenerPorClaveIdempotenciaAsync("clave-nueva", Arg.Any<CancellationToken>())
            .Returns((AutorizacionOTP?)null);
        repo.ObtenerPorIdConBloqueoAsync(consumida.Id, Arg.Any<CancellationToken>())
            .Returns(consumida);
        var sut = CrearSut(repo: repo);

        // Act
        var accion = () => sut.EjecutarAsync(
            OtpAplicacionMother.CrearComandoConsumir(claveIdempotencia: "clave-nueva"),
            CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<OtpYaConsumidoException>()
            .Where(ex => ex.EstadoHttp == 409 && ex.Codigo == OtpYaConsumidoException.CodigoError);
    }

    // RN-PLT-03: Código incorrecto en intentos 1-2 confirma la transacción (sin rollback) y lanza 422 OTP_INVALIDO (nunca 401).
    [Fact]
    public async Task ConsumirOtp_ConCodigoIncorrectoEnIntentoUno_ConfirmaTransaccionYLanza422SinPublicarBloqueo()
    {
        // Arrange
        var autorizacion = OtpAplicacionMother.CrearAutorizacionPendiente();
        var repo = Substitute.For<IAutorizacionOtpRepository>();
        repo.ObtenerPorIdConBloqueoAsync(autorizacion.Id, Arg.Any<CancellationToken>()).Returns(autorizacion);
        var proveedor = Substitute.For<IProveedorCodigoOtp>();
        proveedor.VerificarCodigo(Arg.Any<string>(), Arg.Any<string>()).Returns(false);

        var transaccionConfirmadaSinExcepcion = false;
        var uow = Substitute.For<IUnitOfWork>();
        uow.EjecutarEnTransaccionAsync(Arg.Any<Func<CancellationToken, Task>>(), Arg.Any<CancellationToken>())
            .Returns(async callInfo =>
            {
                await callInfo.Arg<Func<CancellationToken, Task>>()(callInfo.Arg<CancellationToken>());
                transaccionConfirmadaSinExcepcion = true;
            });

        var publicador = Substitute.For<IPublicadorEventosPlataforma>();
        var sut = CrearSut(repo: repo, proveedorCodigo: proveedor, unitOfWork: uow, publicadorEventos: publicador);

        // Act
        var accion = () => sut.EjecutarAsync(
            OtpAplicacionMother.CrearComandoConsumir(codigo: "000000"),
            CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<OtpInvalidoException>()
            .Where(ex => ex.EstadoHttp == 422 && ex.Codigo == OtpInvalidoException.CodigoError);
        transaccionConfirmadaSinExcepcion.Should().BeTrue();
        autorizacion.IntentosFallidos.Should().Be(1);
        autorizacion.Estado.Should().Be(EstadoOtp.Pendiente);
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
        await publicador.DidNotReceiveWithAnyArgs().PublicarEventoSeguridadOtpAsync(default!, default);
    }

    // RN-PLT-03: 3.er fallo consecutivo bloquea por 15 min, confirma transacción, publica EventoSeguridadOTP fuera y lanza 403.
    [Fact]
    public async Task ConsumirOtp_EnTercerIntentoFallido_ConfirmaBloqueoPublicaEventoSeguridadYLanza403()
    {
        // Arrange
        var autorizacion = OtpAplicacionMother.CrearAutorizacionPendiente();
        autorizacion.RegistrarIntentoFallido(OtpAplicacionMother.FechaBaseUtc.AddSeconds(10), Domain.Comun.UsuarioSistema.Id);
        autorizacion.RegistrarIntentoFallido(OtpAplicacionMother.FechaBaseUtc.AddSeconds(20), Domain.Comun.UsuarioSistema.Id);

        var repo = Substitute.For<IAutorizacionOtpRepository>();
        repo.ObtenerPorIdConBloqueoAsync(autorizacion.Id, Arg.Any<CancellationToken>()).Returns(autorizacion);
        var proveedor = Substitute.For<IProveedorCodigoOtp>();
        proveedor.VerificarCodigo(Arg.Any<string>(), Arg.Any<string>()).Returns(false);

        var transaccionConfirmada = false;
        var uow = Substitute.For<IUnitOfWork>();
        uow.EjecutarEnTransaccionAsync(Arg.Any<Func<CancellationToken, Task>>(), Arg.Any<CancellationToken>())
            .Returns(async callInfo =>
            {
                await callInfo.Arg<Func<CancellationToken, Task>>()(callInfo.Arg<CancellationToken>());
                transaccionConfirmada = true;
            });

        var publicador = Substitute.For<IPublicadorEventosPlataforma>();
        EventoSeguridadOtpRegistrado? eventoCapturado = null;
        publicador.PublicarEventoSeguridadOtpAsync(
                Arg.Do<EventoSeguridadOtpRegistrado>(e => eventoCapturado = e),
                Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var instanteFallo = OtpAplicacionMother.FechaBaseUtc.AddMinutes(1);
        var sut = CrearSut(
            repo: repo,
            proveedorCodigo: proveedor,
            unitOfWork: uow,
            publicadorEventos: publicador,
            reloj: new FakeTimeProviderOtp(instanteFallo));

        // Act
        var accion = () => sut.EjecutarAsync(
            OtpAplicacionMother.CrearComandoConsumir(codigo: "999999"),
            CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<OtpBloqueadoException>()
            .Where(ex => ex.EstadoHttp == 403 && ex.Codigo == OtpBloqueadoException.CodigoError);
        transaccionConfirmada.Should().BeTrue();
        autorizacion.Estado.Should().Be(EstadoOtp.Bloqueada);
        autorizacion.IntentosFallidos.Should().Be(3);
        autorizacion.BloqueadoHasta.Should().Be(new DateTimeOffset(2026, 12, 20, 15, 16, 0, TimeSpan.Zero));
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());

        eventoCapturado.Should().NotBeNull();
        eventoCapturado!.AutorizacionOtpId.Should().Be(autorizacion.Id);
        eventoCapturado.UsuarioId.Should().Be(autorizacion.UsuarioId);
        eventoCapturado.MotivoEvento.Should().Be(EventoSeguridadOtpRegistrado.MotivoBloqueadoIntentosFallidos);
        eventoCapturado.IntentosFallidos.Should().Be(3);
        eventoCapturado.BloqueadoHastaUtc.Should().Be(new DateTimeOffset(2026, 12, 20, 15, 16, 0, TimeSpan.Zero));
    }

    // RN-PLT-03: Si el broker falla al publicar EventoSeguridadOTP, registra el error y sigue respondiendo 403 OTP_BLOQUEADO (fire-and-forget).
    [Fact]
    public async Task ConsumirOtp_CuandoFallaBrokerAlBloquear_RegistraFalloYLanza403SinError500()
    {
        // Arrange
        var bloqueada = OtpAplicacionMother.CrearAutorizacionBloqueada();
        var repo = Substitute.For<IAutorizacionOtpRepository>();
        repo.ObtenerPorIdConBloqueoAsync(bloqueada.Id, Arg.Any<CancellationToken>()).Returns(bloqueada);
        var publicador = Substitute.For<IPublicadorEventosPlataforma>();
        publicador.PublicarEventoSeguridadOtpAsync(Arg.Any<EventoSeguridadOtpRegistrado>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("RabbitMQ no disponible"));
        var registradorFallos = Substitute.For<IRegistradorFalloAuditoria>();
        var sut = CrearSut(repo: repo, publicadorEventos: publicador, registradorFallos: registradorFallos);

        // Act
        var accion = () => sut.EjecutarAsync(OtpAplicacionMother.CrearComandoConsumir(), CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<OtpBloqueadoException>()
            .Where(ex => ex.EstadoHttp == 403 && ex.Codigo == OtpBloqueadoException.CodigoError);
        registradorFallos.Received(1).RegistrarErrorPublicacion(
            Arg.Is<string>(a => a.Contains("OTP_INTENTO_BAJO_BLOQUEO_VIGENTE", StringComparison.Ordinal)),
            bloqueada.Id,
            Arg.Any<InvalidOperationException>());
    }

    // RN-PLT-03: OTP vencido (> 5 min) se marca EXPIRADA, confirma transacción y lanza 410 OTP_EXPIRADO.
    [Fact]
    public async Task ConsumirOtp_CuandoExpiroPorTiempo_MarcaExpiradaConfirmaTransaccionYLanza410()
    {
        // Arrange
        var autorizacion = OtpAplicacionMother.CrearAutorizacionPendiente();
        var repo = Substitute.For<IAutorizacionOtpRepository>();
        repo.ObtenerPorIdConBloqueoAsync(autorizacion.Id, Arg.Any<CancellationToken>()).Returns(autorizacion);
        var transaccionConfirmada = false;
        var uow = Substitute.For<IUnitOfWork>();
        uow.EjecutarEnTransaccionAsync(Arg.Any<Func<CancellationToken, Task>>(), Arg.Any<CancellationToken>())
            .Returns(async callInfo =>
            {
                await callInfo.Arg<Func<CancellationToken, Task>>()(callInfo.Arg<CancellationToken>());
                transaccionConfirmada = true;
            });
        var relojVencido = new FakeTimeProviderOtp(OtpAplicacionMother.FechaBaseUtc.AddMinutes(5).AddSeconds(1));
        var sut = CrearSut(repo: repo, unitOfWork: uow, reloj: relojVencido);

        // Act
        var accion = () => sut.EjecutarAsync(OtpAplicacionMother.CrearComandoConsumir(), CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<OtpExpiradoException>()
            .Where(ex => ex.EstadoHttp == 410 && ex.Codigo == OtpExpiradoException.CodigoError);
        transaccionConfirmada.Should().BeTrue();
        autorizacion.Estado.Should().Be(EstadoOtp.Expirada);
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // RN-PLT-03: OTP inexistente lanza 404 OTP_NO_ENCONTRADO.
    [Fact]
    public async Task ConsumirOtp_CuandoNoExisteAutorizacion_Lanza404OtpNoEncontrado()
    {
        // Arrange
        var repo = Substitute.For<IAutorizacionOtpRepository>();
        repo.ObtenerPorIdConBloqueoAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns((AutorizacionOTP?)null);
        var sut = CrearSut(repo: repo);

        // Act
        var accion = () => sut.EjecutarAsync(OtpAplicacionMother.CrearComandoConsumir(), CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<OtpNoEncontradoException>()
            .Where(ex => ex.EstadoHttp == 404 && ex.Codigo == OtpNoEncontradoException.CodigoError);
    }
}
