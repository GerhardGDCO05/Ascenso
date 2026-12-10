using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Application.Rubricas.Comandos.CrearRubrica;
using Ascenso.Postulaciones.Application.Tests.Dobles;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Rubricas.Agregados;
using FluentAssertions;
using FluentValidation;
using NSubstitute;

namespace Ascenso.Postulaciones.Application.Tests.RF07_Rubricas;

// RF-07 (HU 7.1): Caso de uso CrearRubricaCommandHandler — validación, unicidad por programa/convocatoria y persistencia.
public sealed class CrearRubricaCommandHandlerTests
{
    private static readonly DateTimeOffset _fechaFija = new(2026, 11, 29, 15, 30, 0, TimeSpan.Zero);

    private static IUsuarioActual CrearUsuarioAutenticado(Guid? usuarioId = null)
    {
        var usuario = Substitute.For<IUsuarioActual>();
        usuario.EstaAutenticado.Returns(true);
        usuario.UsuarioId.Returns(usuarioId ?? UuidV7.Nuevo());
        return usuario;
    }

    private static CrearRubricaCommandHandler CrearSut(
        IUsuarioActual? usuario = null,
        IRubricaRepository? repo = null,
        IUnitOfWork? uow = null) =>
        new(
            usuario ?? CrearUsuarioAutenticado(),
            repo ?? Substitute.For<IRubricaRepository>(),
            uow ?? Substitute.For<IUnitOfWork>(),
            new CrearRubricaCommandValidator(),
            new FakeTimeProvider(_fechaFija));

    // HU 7.1 (RF-07 / RN-POS-05): Crear una rúbrica nueva persiste el borrador normalizado y confirma en la unidad de trabajo.
    [Fact]
    public async Task CrearRubrica_ConDatosValidosYSinDuplicado_PersisteBorradorConNombreNormalizado()
    {
        // Arrange (Stub de unicidad + Mocks de escritura en repositorio y unidad de trabajo)
        var programaBecaId = UuidV7.Nuevo();
        var convocatoriaId = UuidV7.Nuevo();
        var repo = Substitute.For<IRubricaRepository>();
        RubricaEvaluacion? agregada = null;
        repo.ExistePorProgramaYConvocatoriaAsync(programaBecaId, convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(false);
        repo.AgregarAsync(Arg.Do<RubricaEvaluacion>(r => agregada = r), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
        var sut = CrearSut(repo: repo, uow: uow);
        var comando = new CrearRubricaCommand(programaBecaId, convocatoriaId, "  Rúbrica Beca 2026-II  ");

        // Act
        var resultado = await sut.HandleAsync(comando, CancellationToken.None);

        // Assert
        agregada.Should().NotBeNull();
        await repo.Received(1).AgregarAsync(agregada!, Arg.Any<CancellationToken>());
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
        resultado.Id.Should().Be(agregada!.Id);
        resultado.ProgramaBecaId.Should().Be(programaBecaId);
        resultado.ConvocatoriaId.Should().Be(convocatoriaId);
        resultado.Nombre.Should().Be("Rúbrica Beca 2026-II");
        resultado.Estado.Should().Be("BORRADOR");
        resultado.SoloLectura.Should().BeFalse();
        resultado.SumaPesos.Should().Be(0.00m);
        resultado.DiferenciaPara100.Should().Be(100.00m);
        resultado.Criterios.Should().BeEmpty();
        resultado.RubricaOrigenClonadaId.Should().BeNull();
    }

    // HU 7.1 (RF-07 / RN-POS-05): Si ya existe rúbrica para programa y convocatoria, rechaza con 409 sin persistir.
    [Fact]
    public async Task CrearRubrica_CuandoYaExisteParaProgramaYConvocatoria_LanzaDuplicadaYNoPersiste()
    {
        // Arrange (Stub de unicidad + Mocks para verificar no-persistencia)
        var programaBecaId = UuidV7.Nuevo();
        var convocatoriaId = UuidV7.Nuevo();
        var repo = Substitute.For<IRubricaRepository>();
        repo.ExistePorProgramaYConvocatoriaAsync(programaBecaId, convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(true);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(repo: repo, uow: uow);
        var comando = new CrearRubricaCommand(programaBecaId, convocatoriaId, "Rúbrica Duplicada");

        // Act
        var accion = () => sut.HandleAsync(comando, CancellationToken.None);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<RubricaDuplicadaException>()).Which;
        excepcion.Codigo.Should().Be(RubricaDuplicadaException.CodigoError);
        excepcion.EstadoHttp.Should().Be(409);
        await repo.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 7.1 (RF-07): Un comando con datos inválidos falla con VALIDACION_FALLIDA sin tocar usuario ni persistencia.
    [Fact]
    public async Task CrearRubrica_ConEntradaInvalida_LanzaValidacionFallidaYNoPersiste()
    {
        // Arrange (Dummies de usuario y repositorio + Mock de unidad de trabajo)
        var usuarioDummy = Substitute.For<IUsuarioActual>();
        var repoDummy = Substitute.For<IRubricaRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(usuario: usuarioDummy, repo: repoDummy, uow: uow);
        var comando = new CrearRubricaCommand(UuidV7.Nuevo(), UuidV7.Nuevo(), "   ");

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

    // HU 7.1 (RF-07): Sin identidad autenticada rechaza con 401 NO_AUTENTICADO sin invocar repositorio ni guardar.
    [Fact]
    public async Task CrearRubrica_SinUsuarioAutenticado_LanzaNoAutenticadoYNoPersiste()
    {
        // Arrange (Stub no autenticado + Dummy de repositorio + Mock de unidad de trabajo)
        var usuario = Substitute.For<IUsuarioActual>();
        usuario.EstaAutenticado.Returns(false);
        var repoDummy = Substitute.For<IRubricaRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(usuario: usuario, repo: repoDummy, uow: uow);
        var comando = new CrearRubricaCommand(UuidV7.Nuevo(), UuidV7.Nuevo(), "Rúbrica 2026-II");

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
