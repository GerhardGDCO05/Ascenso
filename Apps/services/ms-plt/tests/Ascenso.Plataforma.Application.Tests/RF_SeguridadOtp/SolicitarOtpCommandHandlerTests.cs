using Ascenso.Plataforma.Application.Comunicaciones.Interfaces;
using Ascenso.Plataforma.Application.Interfaces;
using Ascenso.Plataforma.Application.SeguridadOtp.Comandos.SolicitarOtp;
using Ascenso.Plataforma.Application.SeguridadOtp.Interfaces;
using Ascenso.Plataforma.Application.Tests.RF_SeguridadOtp.ObjectMothers;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Interfaces;
using Ascenso.Plataforma.Domain.SeguridadOtp.Agregados;
using FluentAssertions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Ascenso.Plataforma.Application.Tests.RF_SeguridadOtp;

// RN-PLT-03: Emisión pública de autorización OTP vinculada a operación crítica y envío por correo.
public sealed class SolicitarOtpCommandHandlerTests
{
    private static SolicitarOtpCommandHandler CrearSut(
        IAutorizacionOtpRepository? repo = null,
        IProveedorCodigoOtp? proveedorCodigo = null,
        IResolvedorDestinatarioCorreo? resolvedorCorreo = null,
        IServicioCorreoElectronico? servicioCorreo = null,
        IUnitOfWork? unitOfWork = null,
        IUsuarioActual? usuarioActual = null,
        TimeProvider? reloj = null)
    {
        var proveedor = proveedorCodigo ?? Substitute.For<IProveedorCodigoOtp>();
        if (proveedorCodigo is null)
        {
            proveedor.GenerarCodigoNumerico().Returns(OtpAplicacionMother.CodigoPlanoDefecto);
            proveedor.CalcularHash(OtpAplicacionMother.CodigoPlanoDefecto).Returns(OtpAplicacionMother.CodigoHashDefecto);
        }

        return new SolicitarOtpCommandHandler(
            repo ?? Substitute.For<IAutorizacionOtpRepository>(),
            proveedor,
            resolvedorCorreo ?? Substitute.For<IResolvedorDestinatarioCorreo>(),
            servicioCorreo ?? Substitute.For<IServicioCorreoElectronico>(),
            unitOfWork ?? OtpAplicacionMother.CrearUnitOfWorkTransaccional(),
            usuarioActual ?? OtpAplicacionMother.CrearUsuarioAutenticado(),
            new SolicitarOtpCommandValidator(),
            reloj ?? new FakeTimeProviderOtp(OtpAplicacionMother.FechaBaseUtc));
    }

    // RN-PLT-03: Solicitud válida con claim email envía el código y persiste únicamente el hash salteado (nunca el texto plano).
    [Fact]
    public async Task SolicitarOtp_ConCorreoEnToken_PersisteHashYEnviaCorreoConExpiracionDeCincoMinutos()
    {
        // Arrange (Stubs de entrada + Spies/Mocks de salida)
        var repo = Substitute.For<IAutorizacionOtpRepository>();
        AutorizacionOTP? persistida = null;
        repo.AgregarAsync(Arg.Do<AutorizacionOTP>(a => persistida = a), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        var servicioCorreo = Substitute.For<IServicioCorreoElectronico>();
        var uow = OtpAplicacionMother.CrearUnitOfWorkTransaccional();
        var sut = CrearSut(repo: repo, servicioCorreo: servicioCorreo, unitOfWork: uow);
        var comando = OtpAplicacionMother.CrearComandoSolicitar();

        // Act
        var respuesta = await sut.EjecutarAsync(comando, CancellationToken.None);

        // Assert
        respuesta.AutorizacionOtpId.Should().NotBeEmpty();
        respuesta.FechaExpiracionUtc.Should().Be(new DateTimeOffset(2026, 12, 20, 15, 5, 0, TimeSpan.Zero));
        persistida.Should().NotBeNull();
        persistida!.UsuarioId.Should().Be(OtpAplicacionMother.UsuarioId);
        persistida.CodigoHash.Should().Be(OtpAplicacionMother.CodigoHashDefecto);
        persistida.CodigoHash.Should().NotContain(OtpAplicacionMother.CodigoPlanoDefecto);

        await servicioCorreo.Received(1).EnviarAsync(
            OtpAplicacionMother.CorreoUsuarioDefecto,
            Arg.Is<string>(a => a.Contains("CONFIRMAR_DESEMBOLSO", StringComparison.Ordinal)),
            Arg.Is<string>(c => c.Contains(OtpAplicacionMother.CodigoPlanoDefecto, StringComparison.Ordinal)),
            Arg.Any<CancellationToken>());
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // RN-PLT-03: Cuando el JWT omite email, resuelve correo activo desde plataforma.usuarios.
    [Fact]
    public async Task SolicitarOtp_SinClaimEmail_ResuelveCorreoDesdeUsuariosDePlataforma()
    {
        // Arrange
        var usuarioSinEmail = OtpAplicacionMother.CrearUsuarioAutenticado(correoElectronico: null);
        var resolvedor = Substitute.For<IResolvedorDestinatarioCorreo>();
        resolvedor.ResolverPorUsuarioIdAsync(OtpAplicacionMother.UsuarioId, Arg.Any<CancellationToken>())
            .Returns(new DestinatarioCorreo(OtpAplicacionMother.UsuarioId, "respaldo@ascenso.edu", Activo: true));
        var servicioCorreo = Substitute.For<IServicioCorreoElectronico>();
        var sut = CrearSut(
            resolvedorCorreo: resolvedor,
            servicioCorreo: servicioCorreo,
            usuarioActual: usuarioSinEmail);

        // Act
        var respuesta = await sut.EjecutarAsync(
            OtpAplicacionMother.CrearComandoSolicitar(operacion: "REVOCAR_BECA"),
            CancellationToken.None);

        // Assert
        respuesta.AutorizacionOtpId.Should().NotBeEmpty();
        await servicioCorreo.Received(1).EnviarAsync(
            "respaldo@ascenso.edu",
            Arg.Any<string>(),
            Arg.Is<string>(c => c.Contains(OtpAplicacionMother.CodigoPlanoDefecto, StringComparison.Ordinal)),
            Arg.Any<CancellationToken>());
    }

    // RN-PLT-03: Si el usuario no tiene correo en JWT ni activo en BD, lanza 422 OTP_CORREO_NO_DISPONIBLE y no persiste.
    [Fact]
    public async Task SolicitarOtp_SinCorreoResoluble_LanzaOtpCorreoNoDisponibleYNoPersiste()
    {
        // Arrange
        var usuarioSinEmail = OtpAplicacionMother.CrearUsuarioAutenticado(correoElectronico: null);
        var resolvedor = Substitute.For<IResolvedorDestinatarioCorreo>();
        resolvedor.ResolverPorUsuarioIdAsync(OtpAplicacionMother.UsuarioId, Arg.Any<CancellationToken>())
            .Returns((DestinatarioCorreo?)null);
        var repo = Substitute.For<IAutorizacionOtpRepository>();
        var servicioCorreo = Substitute.For<IServicioCorreoElectronico>();
        var uow = OtpAplicacionMother.CrearUnitOfWorkTransaccional();
        var sut = CrearSut(
            repo: repo,
            resolvedorCorreo: resolvedor,
            servicioCorreo: servicioCorreo,
            unitOfWork: uow,
            usuarioActual: usuarioSinEmail);

        // Act
        var accion = () => sut.EjecutarAsync(OtpAplicacionMother.CrearComandoSolicitar(), CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<OtpCorreoNoDisponibleException>()
            .Where(ex => ex.EstadoHttp == 422 && ex.Codigo == OtpCorreoNoDisponibleException.CodigoError);
        await repo.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
        await servicioCorreo.DidNotReceiveWithAnyArgs().EnviarAsync(default!, default!, default!, default);
    }

    // RN-PLT-03: Si el usuario tiene bloqueo vigente de 15 min, rechaza con 403 OTP_BLOQUEADO sin persistir ni enviar correo.
    [Fact]
    public async Task SolicitarOtp_ConBloqueoVigenteDeQuinceMinutos_LanzaOtpBloqueadoYNoEnviaCorreo()
    {
        // Arrange
        var repo = Substitute.For<IAutorizacionOtpRepository>();
        repo.ExisteBloqueoVigenteUsuarioAsync(
                OtpAplicacionMother.UsuarioId,
                OtpAplicacionMother.FechaBaseUtc,
                Arg.Any<CancellationToken>())
            .Returns(true);
        var servicioCorreo = Substitute.For<IServicioCorreoElectronico>();
        var uow = OtpAplicacionMother.CrearUnitOfWorkTransaccional();
        var sut = CrearSut(repo: repo, servicioCorreo: servicioCorreo, unitOfWork: uow);

        // Act
        var accion = () => sut.EjecutarAsync(OtpAplicacionMother.CrearComandoSolicitar(), CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<OtpBloqueadoException>()
            .Where(ex => ex.EstadoHttp == 403 && ex.Codigo == OtpBloqueadoException.CodigoError);
        await repo.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
        await servicioCorreo.DidNotReceiveWithAnyArgs().EnviarAsync(default!, default!, default!, default);
    }

    // RN-PLT-03: Si falla el envío del correo, no deja una autorización OTP confirmada/huérfana en BD.
    [Fact]
    public async Task SolicitarOtp_CuandoFallaEnvioDeCorreo_NoPersisteAutorizacionHuerfana()
    {
        // Arrange
        var repo = Substitute.For<IAutorizacionOtpRepository>();
        var uow = OtpAplicacionMother.CrearUnitOfWorkTransaccional();
        var servicioCorreo = Substitute.For<IServicioCorreoElectronico>();
        servicioCorreo.EnviarAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("SMTP caído"));
        var sut = CrearSut(repo: repo, servicioCorreo: servicioCorreo, unitOfWork: uow);

        // Act
        var accion = () => sut.EjecutarAsync(OtpAplicacionMother.CrearComandoSolicitar(), CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<InvalidOperationException>();
        await repo.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }
}
