using Ascenso.Postulaciones.Application.Comites.Comandos.AgregarMiembroComite;
using Ascenso.Postulaciones.Application.Comites.Comandos.DesvincularMiembroComite;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Application.Tests.Dobles;
using Ascenso.Postulaciones.Application.Tests.ObjectMothers;
using Ascenso.Postulaciones.Domain.Comites.Agregados;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using FluentAssertions;
using FluentValidation;
using NSubstitute;

namespace Ascenso.Postulaciones.Application.Tests.RF06_Comites;

// RF-06 (HU 6.1): Casos de uso AgregarMiembroComiteCommandHandler y DesvincularMiembroComiteCommandHandler.
public sealed class GestionMiembrosComiteCommandHandlerTests
{
    private static readonly DateTimeOffset _fechaFija = new(2026, 11, 22, 15, 0, 0, TimeSpan.Zero);

    private static IUsuarioActual CrearUsuarioAutenticado(Guid? usuarioId = null)
    {
        var usuario = Substitute.For<IUsuarioActual>();
        usuario.EstaAutenticado.Returns(true);
        usuario.UsuarioId.Returns(usuarioId ?? UuidV7.Nuevo());
        return usuario;
    }

    private static AgregarMiembroComiteCommandHandler CrearSutAgregar(
        IUsuarioActual? usuario = null,
        IComiteEvaluadorRepository? repo = null,
        IUnitOfWork? uow = null) =>
        new(
            usuario ?? CrearUsuarioAutenticado(),
            repo ?? Substitute.For<IComiteEvaluadorRepository>(),
            uow ?? Substitute.For<IUnitOfWork>(),
            new AgregarMiembroComiteCommandValidator(),
            new FakeTimeProvider(_fechaFija));

    private static DesvincularMiembroComiteCommandHandler CrearSutDesvincular(
        IUsuarioActual? usuario = null,
        IComiteEvaluadorRepository? repo = null,
        IUnitOfWork? uow = null) =>
        new(
            usuario ?? CrearUsuarioAutenticado(),
            repo ?? Substitute.For<IComiteEvaluadorRepository>(),
            uow ?? Substitute.For<IUnitOfWork>(),
            new DesvincularMiembroComiteCommandValidator(),
            new FakeTimeProvider(_fechaFija));

    // HU 6.1 (RF-06): Agregar un evaluador INTERNO o EXTERNO incorpora la membresía activa y persiste los cambios.
    [Theory]
    [InlineData("INTERNO", "INTERNO")]
    [InlineData("externo", "EXTERNO")]
    public async Task AgregarMiembro_ConComiteExistenteYTipoValido_PersisteMiembroConRolEvaluador(
        string tipoEntrada,
        string tipoEsperado)
    {
        // Arrange (Stub de lectura de comité + Mock de unidad de trabajo)
        var comite = ComiteEvaluadorMother.ActivoConMiembros();
        var evaluadorId = UuidV7.Nuevo();
        var repo = Substitute.For<IComiteEvaluadorRepository>();
        repo.ObtenerParaActualizarPorIdAsync(comite.Id, Arg.Any<CancellationToken>())
            .Returns(comite);
        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
        var sut = CrearSutAgregar(repo: repo, uow: uow);
        var comando = new AgregarMiembroComiteCommand(comite.Id, evaluadorId, tipoEntrada);

        // Act
        var resultado = await sut.HandleAsync(comando, CancellationToken.None);

        // Assert
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
        resultado.Miembros.Should().HaveCount(2);
        resultado.Miembros.Should().Contain(m =>
            m.UsuarioEvaluadorId == evaluadorId
            && m.Tipo == tipoEsperado
            && m.Rol == "EVALUADOR"
            && m.Activo
            && m.FechaAsignacion == new DateOnly(2026, 11, 22));
    }

    // HU 6.1 (RF-06): Si el comité no existe al agregar miembro, lanza 404 COMITE_NO_ENCONTRADO sin persistir.
    [Fact]
    public async Task AgregarMiembro_CuandoComiteNoExiste_LanzaComiteNoEncontradoYNoPersiste()
    {
        // Arrange (Stub nulo + Mock de unidad de trabajo)
        var comiteId = UuidV7.Nuevo();
        var repo = Substitute.For<IComiteEvaluadorRepository>();
        repo.ObtenerParaActualizarPorIdAsync(comiteId, Arg.Any<CancellationToken>())
            .Returns((ComiteEvaluador?)null);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSutAgregar(repo: repo, uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new AgregarMiembroComiteCommand(comiteId, UuidV7.Nuevo(), "INTERNO"),
            CancellationToken.None);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<ComiteNoEncontradoException>()).Which;
        excepcion.Codigo.Should().Be(ComiteNoEncontradoException.CodigoError);
        excepcion.EstadoHttp.Should().Be(404);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 6.1 (RF-06): Agregar un usuario que ya es miembro activo lanza 409 MIEMBRO_COMITE_DUPLICADO sin persistir.
    [Fact]
    public async Task AgregarMiembro_CuandoUsuarioYaEsMiembroActivo_LanzaDuplicadoYNoPersiste()
    {
        // Arrange (Stub de comité con miembro ya activo + Mock de unidad de trabajo)
        var evaluadorId = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(evaluadoresAdicionalesIds: [evaluadorId]);
        var repo = Substitute.For<IComiteEvaluadorRepository>();
        repo.ObtenerParaActualizarPorIdAsync(comite.Id, Arg.Any<CancellationToken>())
            .Returns(comite);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSutAgregar(repo: repo, uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new AgregarMiembroComiteCommand(comite.Id, evaluadorId, "EXTERNO"),
            CancellationToken.None);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<MiembroComiteDuplicadoException>()).Which;
        excepcion.Codigo.Should().Be(MiembroComiteDuplicadoException.CodigoError);
        excepcion.EstadoHttp.Should().Be(409);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 6.1 (RF-06): Agregar miembro con tipo inválido falla en FluentValidation con VALIDACION_FALLIDA sin tocar puertos.
    [Fact]
    public async Task AgregarMiembro_ConTipoInvalido_LanzaValidacionFallidaYNoInvocaPuertos()
    {
        // Arrange (Dummies de usuario y repositorio + Mock de unidad de trabajo)
        var usuarioDummy = Substitute.For<IUsuarioActual>();
        var repoDummy = Substitute.For<IComiteEvaluadorRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSutAgregar(usuario: usuarioDummy, repo: repoDummy, uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new AgregarMiembroComiteCommand(UuidV7.Nuevo(), UuidV7.Nuevo(), "INVITADO"),
            CancellationToken.None);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<ValidationException>()).Which;
        excepcion.Errors.Should().OnlyContain(error => error.ErrorCode == "VALIDACION_FALLIDA");
        usuarioDummy.ReceivedCalls().Should().BeEmpty();
        repoDummy.ReceivedCalls().Should().BeEmpty();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 6.1 (RF-06): Agregar miembro sin autenticación lanza 401 NO_AUTENTICADO sin tocar repositorio ni unidad de trabajo.
    [Fact]
    public async Task AgregarMiembro_SinUsuarioAutenticado_LanzaNoAutenticadoYNoPersiste()
    {
        // Arrange (Stub no autenticado + Dummy de repositorio + Mock de unidad de trabajo)
        var usuario = Substitute.For<IUsuarioActual>();
        usuario.EstaAutenticado.Returns(false);
        var repoDummy = Substitute.For<IComiteEvaluadorRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSutAgregar(usuario: usuario, repo: repoDummy, uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new AgregarMiembroComiteCommand(UuidV7.Nuevo(), UuidV7.Nuevo(), "INTERNO"),
            CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<NoAutenticadoException>();
        repoDummy.ReceivedCalls().Should().BeEmpty();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 6.1 (RF-06): Desvincular un evaluador activo aplica baja lógica con fecha del reloj y confirma en unidad de trabajo.
    [Fact]
    public async Task DesvincularMiembro_EvaluadorActivo_PersisteBajaLogicaConFechaServidor()
    {
        // Arrange (Stub de comité + Mock de unidad de trabajo)
        var evaluadorId = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(evaluadoresAdicionalesIds: [evaluadorId]);
        var miembro = comite.Miembros.Single(m => m.UsuarioEvaluadorId == evaluadorId);
        var repo = Substitute.For<IComiteEvaluadorRepository>();
        repo.ObtenerParaActualizarPorIdAsync(comite.Id, Arg.Any<CancellationToken>())
            .Returns(comite);
        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
        var sut = CrearSutDesvincular(repo: repo, uow: uow);

        // Act
        var resultado = await sut.HandleAsync(
            new DesvincularMiembroComiteCommand(comite.Id, miembro.Id),
            CancellationToken.None);

        // Assert
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
        var miembroDto = resultado.Miembros.Single(m => m.Id == miembro.Id);
        miembroDto.Activo.Should().BeFalse();
        miembroDto.FechaDesvinculacion.Should().Be(new DateOnly(2026, 11, 22));
    }

    // HU 6.1 (RF-06): Desvincular un miembro ya desvinculado es idempotente y evita guardar cambios innecesarios.
    [Fact]
    public async Task DesvincularMiembro_YaDesvinculado_RetornaDtoSinGuardarCambios()
    {
        // Arrange (Stub de comité con miembro ya desvinculado + Mock de unidad de trabajo)
        var evaluadorId = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(evaluadoresAdicionalesIds: [evaluadorId]);
        var miembro = comite.Miembros.Single(m => m.UsuarioEvaluadorId == evaluadorId);
        comite.DesvincularMiembro(miembro.Id, new DateTimeOffset(2026, 11, 21, 9, 0, 0, TimeSpan.Zero), UuidV7.Nuevo());
        var repo = Substitute.For<IComiteEvaluadorRepository>();
        repo.ObtenerParaActualizarPorIdAsync(comite.Id, Arg.Any<CancellationToken>())
            .Returns(comite);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSutDesvincular(repo: repo, uow: uow);

        // Act
        var resultado = await sut.HandleAsync(
            new DesvincularMiembroComiteCommand(comite.Id, miembro.Id),
            CancellationToken.None);

        // Assert
        var miembroDto = resultado.Miembros.Single(m => m.Id == miembro.Id);
        miembroDto.Activo.Should().BeFalse();
        miembroDto.FechaDesvinculacion.Should().Be(new DateOnly(2026, 11, 21));
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 6.1 (RF-06): Desvincular la jefatura, un miembro inexistente o en comité inexistente falla sin persistir.
    [Fact]
    public async Task DesvincularMiembro_CuandoEsJefatura_LanzaJefaturaNoDesvinculableYNoPersiste()
    {
        // Arrange (Stub de comité + Mock de unidad de trabajo)
        var comite = ComiteEvaluadorMother.ActivoConMiembros();
        var jefatura = comite.Miembros.Single();
        var repo = Substitute.For<IComiteEvaluadorRepository>();
        repo.ObtenerParaActualizarPorIdAsync(comite.Id, Arg.Any<CancellationToken>())
            .Returns(comite);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSutDesvincular(repo: repo, uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new DesvincularMiembroComiteCommand(comite.Id, jefatura.Id),
            CancellationToken.None);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<JefaturaNoDesvinculableException>()).Which;
        excepcion.Codigo.Should().Be(JefaturaNoDesvinculableException.CodigoError);
        excepcion.EstadoHttp.Should().Be(422);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 6.1 (RF-06): Si el comité no existe al desvincular miembro, lanza 404 COMITE_NO_ENCONTRADO sin persistir.
    [Fact]
    public async Task DesvincularMiembro_CuandoComiteNoExiste_LanzaComiteNoEncontradoYNoPersiste()
    {
        // Arrange (Stub nulo + Mock de unidad de trabajo)
        var comiteId = UuidV7.Nuevo();
        var repo = Substitute.For<IComiteEvaluadorRepository>();
        repo.ObtenerParaActualizarPorIdAsync(comiteId, Arg.Any<CancellationToken>())
            .Returns((ComiteEvaluador?)null);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSutDesvincular(repo: repo, uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new DesvincularMiembroComiteCommand(comiteId, UuidV7.Nuevo()),
            CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<ComiteNoEncontradoException>();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 6.1 (RF-06): Si el miembro no pertenece al comité, lanza 404 MIEMBRO_COMITE_NO_ENCONTRADO sin persistir.
    [Fact]
    public async Task DesvincularMiembro_CuandoMiembroNoPerteneceAlComite_LanzaMiembroNoEncontradoYNoPersiste()
    {
        // Arrange (Stub de comité + Mock de unidad de trabajo)
        var comite = ComiteEvaluadorMother.ActivoConMiembros();
        var repo = Substitute.For<IComiteEvaluadorRepository>();
        repo.ObtenerParaActualizarPorIdAsync(comite.Id, Arg.Any<CancellationToken>())
            .Returns(comite);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSutDesvincular(repo: repo, uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new DesvincularMiembroComiteCommand(comite.Id, UuidV7.Nuevo()),
            CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<MiembroComiteNoEncontradoException>();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 6.1 (RF-06): Desvincular con identificadores vacíos falla con VALIDACION_FALLIDA sin tocar identidad ni persistencia.
    [Fact]
    public async Task DesvincularMiembro_ConEntradaInvalida_LanzaValidacionFallidaYNoInvocaPuertos()
    {
        // Arrange (Dummies de usuario y repositorio + Mock de unidad de trabajo)
        var usuarioDummy = Substitute.For<IUsuarioActual>();
        var repoDummy = Substitute.For<IComiteEvaluadorRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSutDesvincular(usuario: usuarioDummy, repo: repoDummy, uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new DesvincularMiembroComiteCommand(Guid.Empty, Guid.Empty),
            CancellationToken.None);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<ValidationException>()).Which;
        excepcion.Errors.Should().OnlyContain(error => error.ErrorCode == "VALIDACION_FALLIDA");
        usuarioDummy.ReceivedCalls().Should().BeEmpty();
        repoDummy.ReceivedCalls().Should().BeEmpty();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 6.1 (RF-06): Desvincular sin usuario autenticado lanza 401 NO_AUTENTICADO sin tocar repositorio ni guardar.
    [Fact]
    public async Task DesvincularMiembro_SinUsuarioAutenticado_LanzaNoAutenticadoYNoPersiste()
    {
        // Arrange (Stub no autenticado + Dummy de repositorio + Mock de unidad de trabajo)
        var usuario = Substitute.For<IUsuarioActual>();
        usuario.EstaAutenticado.Returns(false);
        var repoDummy = Substitute.For<IComiteEvaluadorRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSutDesvincular(usuario: usuario, repo: repoDummy, uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new DesvincularMiembroComiteCommand(UuidV7.Nuevo(), UuidV7.Nuevo()),
            CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<NoAutenticadoException>();
        repoDummy.ReceivedCalls().Should().BeEmpty();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }
}
