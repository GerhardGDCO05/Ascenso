using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Application.Rubricas.Comandos.PublicarRubrica;
using Ascenso.Postulaciones.Application.Tests.Dobles;
using Ascenso.Postulaciones.Application.Tests.ObjectMothers;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Rubricas.Agregados;
using FluentAssertions;
using FluentValidation;
using NSubstitute;

namespace Ascenso.Postulaciones.Application.Tests.RF07_Rubricas;

// RF-07 (HU 7.1): Caso de uso PublicarRubricaCommandHandler — validación de identificador, publicación al 100.00 y persistencia.
public sealed class PublicarRubricaCommandHandlerTests
{
    private static readonly DateTimeOffset _fechaFija = new(2026, 11, 29, 15, 30, 0, TimeSpan.Zero);

    private static IUsuarioActual CrearUsuarioAutenticado(Guid? usuarioId = null)
    {
        var usuario = Substitute.For<IUsuarioActual>();
        usuario.EstaAutenticado.Returns(true);
        usuario.UsuarioId.Returns(usuarioId ?? UuidV7.Nuevo());
        return usuario;
    }

    private static PublicarRubricaCommandHandler CrearSut(
        IUsuarioActual? usuario = null,
        IRubricaRepository? repo = null,
        IUnitOfWork? uow = null) =>
        new(
            usuario ?? CrearUsuarioAutenticado(),
            repo ?? Substitute.For<IRubricaRepository>(),
            uow ?? Substitute.For<IUnitOfWork>(),
            new FakeTimeProvider(_fechaFija));

    // HU 7.1 (RF-07 / RN-POS-05): Publicar una rúbrica con suma exacta 100.00 persiste estado PUBLICADA con la fecha del reloj.
    [Fact]
    public async Task PublicarRubrica_ConPesosExactos100_PersisteEstadoPublicadaConFechaDelReloj()
    {
        // Arrange (Stub de lectura + Mock de unidad de trabajo)
        var rubrica = RubricaEvaluacionMother.EnBorrador();
        var repo = Substitute.For<IRubricaRepository>();
        repo.ObtenerParaActualizarPorIdAsync(rubrica.Id, Arg.Any<CancellationToken>())
            .Returns(rubrica);
        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
        var sut = CrearSut(repo: repo, uow: uow);

        // Act
        var resultado = await sut.HandleAsync(new PublicarRubricaCommand(rubrica.Id), CancellationToken.None);

        // Assert
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
        resultado.Id.Should().Be(rubrica.Id);
        resultado.Estado.Should().Be("PUBLICADA");
        resultado.SoloLectura.Should().BeTrue();
        resultado.FechaPublicacion.Should().Be(_fechaFija);
        resultado.SumaPesos.Should().Be(100.00m);
        resultado.DiferenciaPara100.Should().Be(0.00m);
    }

    // HU 7.1 (RF-07): Publicar con RubricaId vacío falla con VALIDACION_FALLIDA sin tocar usuario ni persistencia.
    [Fact]
    public async Task PublicarRubrica_ConRubricaIdVacio_LanzaValidacionFallidaYNoPersiste()
    {
        // Arrange (Dummies de usuario y repositorio + Mock de unidad de trabajo)
        var usuarioDummy = Substitute.For<IUsuarioActual>();
        var repoDummy = Substitute.For<IRubricaRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(usuario: usuarioDummy, repo: repoDummy, uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new PublicarRubricaCommand(Guid.Empty), CancellationToken.None);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<ValidationException>()).Which;
        excepcion.Errors.Should().ContainSingle(e =>
            e.PropertyName == nameof(PublicarRubricaCommand.RubricaId)
            && e.ErrorCode == "VALIDACION_FALLIDA");
        usuarioDummy.ReceivedCalls().Should().BeEmpty();
        repoDummy.ReceivedCalls().Should().BeEmpty();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 7.1 (RF-07): Publicar sin usuario autenticado rechaza con 401 sin tocar repositorio ni guardar.
    [Fact]
    public async Task PublicarRubrica_SinUsuarioAutenticado_LanzaNoAutenticadoYNoPersiste()
    {
        // Arrange (Stub no autenticado + Dummy de repositorio + Mock de unidad de trabajo)
        var usuario = Substitute.For<IUsuarioActual>();
        usuario.EstaAutenticado.Returns(false);
        var repoDummy = Substitute.For<IRubricaRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(usuario: usuario, repo: repoDummy, uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new PublicarRubricaCommand(UuidV7.Nuevo()), CancellationToken.None);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<NoAutenticadoException>()).Which;
        excepcion.Codigo.Should().Be(NoAutenticadoException.CodigoError);
        excepcion.EstadoHttp.Should().Be(401);
        repoDummy.ReceivedCalls().Should().BeEmpty();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 7.1 (RF-07): Publicar una rúbrica inexistente falla con 404 sin persistir.
    [Fact]
    public async Task PublicarRubrica_CuandoRubricaNoExiste_LanzaRubricaNoEncontradaYNoPersiste()
    {
        // Arrange (Stub nulo tipado + Mock de unidad de trabajo)
        var rubricaId = UuidV7.Nuevo();
        var repo = Substitute.For<IRubricaRepository>();
        repo.ObtenerParaActualizarPorIdAsync(rubricaId, Arg.Any<CancellationToken>())
            .Returns((RubricaEvaluacion?)null);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(repo: repo, uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new PublicarRubricaCommand(rubricaId), CancellationToken.None);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<RubricaNoEncontradaException>()).Which;
        excepcion.Codigo.Should().Be(RubricaNoEncontradaException.CodigoError);
        excepcion.EstadoHttp.Should().Be(404);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 7.1 (RF-07 / RN-POS-05): Publicar una rúbrica con pesos incompletos falla con 422 PESOS_INVALIDOS sin persistir.
    [Fact]
    public async Task PublicarRubrica_ConPesosIncompletos_LanzaPesosInvalidosYNoPersiste()
    {
        // Arrange (Stub con pesos incompletos + Mock de unidad de trabajo)
        var rubrica = RubricaEvaluacionMother.EnBorradorConPesosIncompletos();
        var repo = Substitute.For<IRubricaRepository>();
        repo.ObtenerParaActualizarPorIdAsync(rubrica.Id, Arg.Any<CancellationToken>())
            .Returns(rubrica);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(repo: repo, uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new PublicarRubricaCommand(rubrica.Id), CancellationToken.None);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<PesosInvalidosException>()).Which;
        excepcion.Codigo.Should().Be(PesosInvalidosException.CodigoError);
        excepcion.EstadoHttp.Should().Be(422);
        excepcion.SumaPesos.Should().Be(60.00m);
        excepcion.DiferenciaPara100.Should().Be(40.00m);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 7.1 (RF-07 / RN-POS-05): Republicar una rúbrica ya publicada rechaza con 409 RUBRICA_BLOQUEADA sin persistir.
    [Fact]
    public async Task PublicarRubrica_CuandoYaEstaPublicada_LanzaRubricaBloqueadaYNoPersiste()
    {
        // Arrange (Stub con rúbrica publicada + Mock de unidad de trabajo)
        var rubrica = RubricaEvaluacionMother.Publicada();
        var repo = Substitute.For<IRubricaRepository>();
        repo.ObtenerParaActualizarPorIdAsync(rubrica.Id, Arg.Any<CancellationToken>())
            .Returns(rubrica);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(repo: repo, uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new PublicarRubricaCommand(rubrica.Id), CancellationToken.None);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<RubricaBloqueadaException>()).Which;
        excepcion.Codigo.Should().Be(RubricaBloqueadaException.CodigoError);
        excepcion.EstadoHttp.Should().Be(409);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }
}
