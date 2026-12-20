using Ascenso.Postulaciones.Application.Comites.Comandos.CrearComiteEvaluador;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Application.Tests.Dobles;
using Ascenso.Postulaciones.Domain.Comites.Agregados;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using FluentAssertions;
using FluentValidation;
using NSubstitute;

namespace Ascenso.Postulaciones.Application.Tests.RF06_Comites;

// RF-06 (HU 6.1): Caso de uso CrearComiteEvaluadorCommandHandler — validación, unicidad por programa/convocatoria y persistencia.
public sealed class CrearComiteEvaluadorCommandHandlerTests
{
    private static readonly DateTimeOffset _fechaFija = new(2026, 11, 21, 14, 0, 0, TimeSpan.Zero);

    private static IUsuarioActual CrearUsuarioAutenticado(Guid? usuarioId = null)
    {
        var usuario = Substitute.For<IUsuarioActual>();
        usuario.EstaAutenticado.Returns(true);
        usuario.UsuarioId.Returns(usuarioId ?? UuidV7.Nuevo());
        return usuario;
    }

    private static CrearComiteEvaluadorCommandHandler CrearSut(
        IUsuarioActual? usuario = null,
        IComiteEvaluadorRepository? repo = null,
        IUnitOfWork? uow = null) =>
        new(
            usuario ?? CrearUsuarioAutenticado(),
            repo ?? Substitute.For<IComiteEvaluadorRepository>(),
            uow ?? Substitute.For<IUnitOfWork>(),
            new CrearComiteEvaluadorCommandValidator(),
            new FakeTimeProvider(_fechaFija));

    // HU 6.1 (RF-06): Conformar un comité nuevo persiste el agregado activo con jefatura interna y confirma en la unidad de trabajo.
    [Fact]
    public async Task CrearComite_ConDatosValidosYSinDuplicado_PersisteComiteConJefaturaInterna()
    {
        // Arrange (Stub de unicidad + Spy/Mocks de escritura en repositorio y unidad de trabajo)
        var coordinadorId = UuidV7.Nuevo();
        var programaId = UuidV7.Nuevo();
        var convocatoriaId = UuidV7.Nuevo();
        var jefaturaId = UuidV7.Nuevo();
        var repo = Substitute.For<IComiteEvaluadorRepository>();
        ComiteEvaluador? comiteAgregado = null;
        repo.ExistePorProgramaYConvocatoriaAsync(programaId, convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(false);
        repo.AgregarAsync(Arg.Do<ComiteEvaluador>(c => comiteAgregado = c), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
        var sut = CrearSut(usuario: CrearUsuarioAutenticado(coordinadorId), repo: repo, uow: uow);
        var comando = new CrearComiteEvaluadorCommand(
            programaId,
            convocatoriaId,
            "  Comité Excelencia 2026-II  ",
            jefaturaId);

        // Act
        var resultado = await sut.HandleAsync(comando, CancellationToken.None);

        // Assert
        comiteAgregado.Should().NotBeNull();
        await repo.Received(1).AgregarAsync(comiteAgregado!, Arg.Any<CancellationToken>());
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
        resultado.Id.Should().Be(comiteAgregado!.Id);
        resultado.ProgramaBecaId.Should().Be(programaId);
        resultado.ConvocatoriaId.Should().Be(convocatoriaId);
        resultado.Nombre.Should().Be("Comité Excelencia 2026-II");
        resultado.JefaturaUsuarioId.Should().Be(jefaturaId);
        resultado.ConformadoPorUsuarioId.Should().Be(coordinadorId);
        resultado.FechaConformacion.Should().Be(new DateOnly(2026, 11, 21));
        resultado.Activo.Should().BeTrue();
        resultado.Version.Should().Be(1);
        resultado.Miembros.Should().ContainSingle();
        resultado.Miembros[0].UsuarioEvaluadorId.Should().Be(jefaturaId);
        resultado.Miembros[0].Tipo.Should().Be("INTERNO");
        resultado.Miembros[0].Rol.Should().Be("JEFATURA");
        resultado.Miembros[0].Activo.Should().BeTrue();
    }

    // HU 6.1 (RF-06): Si ya existe comité para el programa y convocatoria, rechaza con 409 COMITE_DUPLICADO sin persistir.
    [Fact]
    public async Task CrearComite_CuandoYaExisteParaProgramaYConvocatoria_LanzaDuplicadoYNoPersiste()
    {
        // Arrange (Stub de unicidad + Mocks para verificar no-persistencia)
        var programaId = UuidV7.Nuevo();
        var convocatoriaId = UuidV7.Nuevo();
        var repo = Substitute.For<IComiteEvaluadorRepository>();
        repo.ExistePorProgramaYConvocatoriaAsync(programaId, convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(true);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(repo: repo, uow: uow);
        var comando = new CrearComiteEvaluadorCommand(programaId, convocatoriaId, "Comité Duplicado", UuidV7.Nuevo());

        // Act
        var accion = () => sut.HandleAsync(comando, CancellationToken.None);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<ComiteDuplicadoException>()).Which;
        excepcion.Codigo.Should().Be(ComiteDuplicadoException.CodigoError);
        excepcion.EstadoHttp.Should().Be(409);
        await repo.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 6.1 (RF-06): Una entrada inválida falla con VALIDACION_FALLIDA sin invocar identidad ni persistencia.
    [Fact]
    public async Task CrearComite_ConEntradaInvalida_LanzaValidacionFallidaYNoPersiste()
    {
        // Arrange (Dummies de usuario y repositorio + Mock de unidad de trabajo)
        var usuarioDummy = Substitute.For<IUsuarioActual>();
        var repoDummy = Substitute.For<IComiteEvaluadorRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(usuario: usuarioDummy, repo: repoDummy, uow: uow);
        var comando = new CrearComiteEvaluadorCommand(Guid.Empty, UuidV7.Nuevo(), "   ", UuidV7.Nuevo());

        // Act
        var accion = () => sut.HandleAsync(comando, CancellationToken.None);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<ValidationException>()).Which;
        excepcion.Errors.Should().NotBeEmpty();
        excepcion.Errors.Should().OnlyContain(error => error.ErrorCode == "VALIDACION_FALLIDA");
        usuarioDummy.ReceivedCalls().Should().BeEmpty();
        repoDummy.ReceivedCalls().Should().BeEmpty();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 6.1 (RF-06): Sin usuario autenticado rechaza con 401 NO_AUTENTICADO sin invocar repositorio ni guardar.
    [Fact]
    public async Task CrearComite_SinUsuarioAutenticado_LanzaNoAutenticadoYNoPersiste()
    {
        // Arrange (Stub no autenticado + Dummy de repositorio + Mock de unidad de trabajo)
        var usuario = Substitute.For<IUsuarioActual>();
        usuario.EstaAutenticado.Returns(false);
        var repoDummy = Substitute.For<IComiteEvaluadorRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(usuario: usuario, repo: repoDummy, uow: uow);
        var comando = new CrearComiteEvaluadorCommand(UuidV7.Nuevo(), UuidV7.Nuevo(), "Comité", UuidV7.Nuevo());

        // Act
        var accion = () => sut.HandleAsync(comando, CancellationToken.None);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<NoAutenticadoException>()).Which;
        excepcion.Codigo.Should().Be(NoAutenticadoException.CodigoError);
        excepcion.EstadoHttp.Should().Be(401);
        repoDummy.ReceivedCalls().Should().BeEmpty();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }
}
