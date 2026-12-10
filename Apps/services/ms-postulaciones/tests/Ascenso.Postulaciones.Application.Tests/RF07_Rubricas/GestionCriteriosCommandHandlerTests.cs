using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Application.Rubricas.Comandos.AgregarCriterio;
using Ascenso.Postulaciones.Application.Rubricas.Comandos.EditarCriterio;
using Ascenso.Postulaciones.Application.Rubricas.Comandos.EliminarCriterio;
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

// RF-07 (HU 7.1): Casos de uso de gestión de criterios (Agregar, Editar y Eliminar) con dominio real y verificación de persistencia.
public sealed class GestionCriteriosCommandHandlerTests
{
    private static readonly DateTimeOffset _fechaFija = new(2026, 11, 29, 15, 30, 0, TimeSpan.Zero);

    private static IUsuarioActual CrearUsuarioAutenticado(Guid? usuarioId = null)
    {
        var usuario = Substitute.For<IUsuarioActual>();
        usuario.EstaAutenticado.Returns(true);
        usuario.UsuarioId.Returns(usuarioId ?? UuidV7.Nuevo());
        return usuario;
    }

    private static AgregarCriterioCommandHandler CrearSutAgregar(
        IUsuarioActual? usuario = null,
        IRubricaRepository? repo = null,
        IUnitOfWork? uow = null) =>
        new(
            usuario ?? CrearUsuarioAutenticado(),
            repo ?? Substitute.For<IRubricaRepository>(),
            uow ?? Substitute.For<IUnitOfWork>(),
            new AgregarCriterioCommandValidator(),
            new FakeTimeProvider(_fechaFija));

    private static EditarCriterioCommandHandler CrearSutEditar(
        IUsuarioActual? usuario = null,
        IRubricaRepository? repo = null,
        IUnitOfWork? uow = null) =>
        new(
            usuario ?? CrearUsuarioAutenticado(),
            repo ?? Substitute.For<IRubricaRepository>(),
            uow ?? Substitute.For<IUnitOfWork>(),
            new EditarCriterioCommandValidator(),
            new FakeTimeProvider(_fechaFija));

    private static EliminarCriterioCommandHandler CrearSutEliminar(
        IUsuarioActual? usuario = null,
        IRubricaRepository? repo = null,
        IUnitOfWork? uow = null) =>
        new(
            usuario ?? CrearUsuarioAutenticado(),
            repo ?? Substitute.For<IRubricaRepository>(),
            uow ?? Substitute.For<IUnitOfWork>(),
            new FakeTimeProvider(_fechaFija));

    // HU 7.1 (RF-07 / RN-POS-05): Agregar un criterio en borrador coordina el agregado, recalcula totales y persiste.
    [Fact]
    public async Task AgregarCriterio_EnRubricaEnBorrador_PersisteCriterioYRecalculaSumaPesos()
    {
        // Arrange (Stub de lectura + Mock de unidad de trabajo)
        var rubrica = RubricaEvaluacionMother.EnBorrador();
        var repo = Substitute.For<IRubricaRepository>();
        repo.ObtenerParaActualizarPorIdAsync(rubrica.Id, Arg.Any<CancellationToken>())
            .Returns(rubrica);
        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
        var sut = CrearSutAgregar(repo: repo, uow: uow);
        var comando = new AgregarCriterioCommand(
            rubrica.Id,
            "Entrevista Personal",
            "Valoración integral del candidato.",
            15.00m,
            0.00m,
            20.00m);

        // Act
        var resultado = await sut.HandleAsync(comando, CancellationToken.None);

        // Assert
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
        resultado.Estado.Should().Be("BORRADOR");
        resultado.Criterios.Should().HaveCount(3);
        resultado.SumaPesos.Should().Be(115.00m);
        resultado.DiferenciaPara100.Should().Be(-15.00m);
        resultado.Criterios[^1].Orden.Should().Be(3);
    }

    // HU 7.1 (RF-07): Agregar criterio sobre rúbrica inexistente falla con 404 sin persistir.
    [Fact]
    public async Task AgregarCriterio_CuandoRubricaNoExiste_LanzaRubricaNoEncontradaYNoPersiste()
    {
        // Arrange (Stub nulo tipado + Mock de unidad de trabajo)
        var rubricaId = UuidV7.Nuevo();
        var repo = Substitute.For<IRubricaRepository>();
        repo.ObtenerParaActualizarPorIdAsync(rubricaId, Arg.Any<CancellationToken>())
            .Returns((RubricaEvaluacion?)null);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSutAgregar(repo: repo, uow: uow);
        var comando = new AgregarCriterioCommand(rubricaId, "Entrevista", "Descripción", 15.00m, 0.00m, 20.00m);

        // Act
        var accion = () => sut.HandleAsync(comando, CancellationToken.None);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<RubricaNoEncontradaException>()).Which;
        excepcion.Codigo.Should().Be(RubricaNoEncontradaException.CodigoError);
        excepcion.EstadoHttp.Should().Be(404);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 7.1 (RF-07 / RN-POS-05): Agregar criterio en rúbrica publicada rechaza con 409 RUBRICA_BLOQUEADA sin persistir.
    [Fact]
    public async Task AgregarCriterio_EnRubricaPublicada_LanzaRubricaBloqueadaYNoPersiste()
    {
        // Arrange (Stub con rúbrica publicada + Mock de unidad de trabajo)
        var rubrica = RubricaEvaluacionMother.Publicada();
        var repo = Substitute.For<IRubricaRepository>();
        repo.ObtenerParaActualizarPorIdAsync(rubrica.Id, Arg.Any<CancellationToken>())
            .Returns(rubrica);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSutAgregar(repo: repo, uow: uow);
        var comando = new AgregarCriterioCommand(rubrica.Id, "Entrevista", "Descripción", 15.00m, 0.00m, 20.00m);

        // Act
        var accion = () => sut.HandleAsync(comando, CancellationToken.None);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<RubricaBloqueadaException>()).Which;
        excepcion.Codigo.Should().Be(RubricaBloqueadaException.CodigoError);
        excepcion.EstadoHttp.Should().Be(409);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 7.1 (RF-07): Agregar criterio con datos inválidos falla con VALIDACION_FALLIDA sin tocar repositorio ni guardar.
    [Fact]
    public async Task AgregarCriterio_ConDatosInvalidos_LanzaValidacionFallidaYNoPersiste()
    {
        // Arrange (Dummy de repositorio + Mock de unidad de trabajo)
        var repoDummy = Substitute.For<IRubricaRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSutAgregar(repo: repoDummy, uow: uow);
        var comando = new AgregarCriterioCommand(UuidV7.Nuevo(), string.Empty, "Descripción", 0m, 10m, 5m);

        // Act
        var accion = () => sut.HandleAsync(comando, CancellationToken.None);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<ValidationException>()).Which;
        excepcion.Errors.Should().NotBeEmpty();
        excepcion.Errors.Should().OnlyContain(error => error.ErrorCode == "VALIDACION_FALLIDA");
        repoDummy.ReceivedCalls().Should().BeEmpty();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 7.1 (RF-07): Agregar criterio sin usuario autenticado falla con 401 sin tocar repositorio ni guardar.
    [Fact]
    public async Task AgregarCriterio_SinUsuarioAutenticado_LanzaNoAutenticadoYNoPersiste()
    {
        // Arrange (Stub no autenticado + Dummy de repositorio + Mock de unidad de trabajo)
        var usuario = Substitute.For<IUsuarioActual>();
        usuario.EstaAutenticado.Returns(false);
        var repoDummy = Substitute.For<IRubricaRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSutAgregar(usuario: usuario, repo: repoDummy, uow: uow);
        var comando = new AgregarCriterioCommand(UuidV7.Nuevo(), "Entrevista", "Descripción", 15.00m, 0.00m, 20.00m);

        // Act
        var accion = () => sut.HandleAsync(comando, CancellationToken.None);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<NoAutenticadoException>()).Which;
        excepcion.Codigo.Should().Be(NoAutenticadoException.CodigoError);
        excepcion.EstadoHttp.Should().Be(401);
        repoDummy.ReceivedCalls().Should().BeEmpty();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 7.1 (RF-07 / RN-POS-05): Editar un criterio en borrador actualiza valores, recalcula totales y persiste.
    [Fact]
    public async Task EditarCriterio_EnRubricaEnBorrador_ActualizaCriterioYPersisteCambios()
    {
        // Arrange (Stub de lectura + Mock de unidad de trabajo)
        var rubrica = RubricaEvaluacionMother.EnBorrador();
        var primerCriterioId = rubrica.Criterios.OrderBy(c => c.Orden).First().Id;
        var repo = Substitute.For<IRubricaRepository>();
        repo.ObtenerParaActualizarPorIdAsync(rubrica.Id, Arg.Any<CancellationToken>())
            .Returns(rubrica);
        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
        var sut = CrearSutEditar(repo: repo, uow: uow);
        var comando = new EditarCriterioCommand(
            rubrica.Id,
            primerCriterioId,
            "Mérito Académico Ajustado",
            "Promedio ponderado actualizado.",
            55.00m,
            0.00m,
            100.00m);

        // Act
        var resultado = await sut.HandleAsync(comando, CancellationToken.None);

        // Assert
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
        resultado.Estado.Should().Be("BORRADOR");
        resultado.Criterios.Should().HaveCount(2);
        resultado.Criterios[0].Nombre.Should().Be("Mérito Académico Ajustado");
        resultado.SumaPesos.Should().Be(95.00m);
        resultado.DiferenciaPara100.Should().Be(5.00m);
    }

    // HU 7.1 (RF-07): Editar criterio en rúbrica inexistente falla con 404 sin persistir.
    [Fact]
    public async Task EditarCriterio_CuandoRubricaNoExiste_LanzaRubricaNoEncontradaYNoPersiste()
    {
        // Arrange (Stub nulo tipado + Mock de unidad de trabajo)
        var rubricaId = UuidV7.Nuevo();
        var repo = Substitute.For<IRubricaRepository>();
        repo.ObtenerParaActualizarPorIdAsync(rubricaId, Arg.Any<CancellationToken>())
            .Returns((RubricaEvaluacion?)null);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSutEditar(repo: repo, uow: uow);
        var comando = new EditarCriterioCommand(rubricaId, UuidV7.Nuevo(), "Nombre", "Descripción", 50.00m, 0.00m, 20.00m);

        // Act
        var accion = () => sut.HandleAsync(comando, CancellationToken.None);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<RubricaNoEncontradaException>()).Which;
        excepcion.Codigo.Should().Be(RubricaNoEncontradaException.CodigoError);
        excepcion.EstadoHttp.Should().Be(404);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 7.1 (RF-07): Editar un criterio inexistente dentro de la rúbrica falla con 404 CRITERIO_NO_ENCONTRADO sin persistir.
    [Fact]
    public async Task EditarCriterio_CuandoCriterioNoExiste_LanzaCriterioNoEncontradoYNoPersiste()
    {
        // Arrange (Stub con rúbrica en borrador + Mock de unidad de trabajo)
        var rubrica = RubricaEvaluacionMother.EnBorrador();
        var repo = Substitute.For<IRubricaRepository>();
        repo.ObtenerParaActualizarPorIdAsync(rubrica.Id, Arg.Any<CancellationToken>())
            .Returns(rubrica);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSutEditar(repo: repo, uow: uow);
        var comando = new EditarCriterioCommand(rubrica.Id, UuidV7.Nuevo(), "Nombre", "Descripción", 50.00m, 0.00m, 20.00m);

        // Act
        var accion = () => sut.HandleAsync(comando, CancellationToken.None);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<CriterioNoEncontradoException>()).Which;
        excepcion.Codigo.Should().Be(CriterioNoEncontradoException.CodigoError);
        excepcion.EstadoHttp.Should().Be(404);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 7.2 (RF-07 / RN-POS-05): Editar criterio en rúbrica bloqueada rechaza con 409 RUBRICA_BLOQUEADA sin persistir.
    [Fact]
    public async Task EditarCriterio_EnRubricaBloqueada_LanzaRubricaBloqueadaYNoPersiste()
    {
        // Arrange (Stub con rúbrica bloqueada + Mock de unidad de trabajo)
        var rubrica = RubricaEvaluacionMother.Bloqueada();
        var criterioId = rubrica.Criterios.First().Id;
        var repo = Substitute.For<IRubricaRepository>();
        repo.ObtenerParaActualizarPorIdAsync(rubrica.Id, Arg.Any<CancellationToken>())
            .Returns(rubrica);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSutEditar(repo: repo, uow: uow);
        var comando = new EditarCriterioCommand(rubrica.Id, criterioId, "Nombre", "Descripción", 50.00m, 0.00m, 20.00m);

        // Act
        var accion = () => sut.HandleAsync(comando, CancellationToken.None);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<RubricaBloqueadaException>()).Which;
        excepcion.Codigo.Should().Be(RubricaBloqueadaException.CodigoError);
        excepcion.EstadoHttp.Should().Be(409);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 7.1 (RF-07): Editar criterio con datos inválidos falla con VALIDACION_FALLIDA sin tocar repositorio ni guardar.
    [Fact]
    public async Task EditarCriterio_ConDatosInvalidos_LanzaValidacionFallidaYNoPersiste()
    {
        // Arrange (Dummy de repositorio + Mock de unidad de trabajo)
        var repoDummy = Substitute.For<IRubricaRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSutEditar(repo: repoDummy, uow: uow);
        var comando = new EditarCriterioCommand(UuidV7.Nuevo(), Guid.Empty, "Nombre", string.Empty, 120m, 0m, 10m);

        // Act
        var accion = () => sut.HandleAsync(comando, CancellationToken.None);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<ValidationException>()).Which;
        excepcion.Errors.Should().NotBeEmpty();
        excepcion.Errors.Should().OnlyContain(error => error.ErrorCode == "VALIDACION_FALLIDA");
        repoDummy.ReceivedCalls().Should().BeEmpty();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 7.1 (RF-07): Editar criterio sin usuario autenticado falla con 401 sin tocar repositorio ni guardar.
    [Fact]
    public async Task EditarCriterio_SinUsuarioAutenticado_LanzaNoAutenticadoYNoPersiste()
    {
        // Arrange (Stub no autenticado + Dummy de repositorio + Mock de unidad de trabajo)
        var usuario = Substitute.For<IUsuarioActual>();
        usuario.EstaAutenticado.Returns(false);
        var repoDummy = Substitute.For<IRubricaRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSutEditar(usuario: usuario, repo: repoDummy, uow: uow);
        var comando = new EditarCriterioCommand(UuidV7.Nuevo(), UuidV7.Nuevo(), "Nombre", "Descripción", 50.00m, 0.00m, 20.00m);

        // Act
        var accion = () => sut.HandleAsync(comando, CancellationToken.None);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<NoAutenticadoException>()).Which;
        excepcion.Codigo.Should().Be(NoAutenticadoException.CodigoError);
        excepcion.EstadoHttp.Should().Be(401);
        repoDummy.ReceivedCalls().Should().BeEmpty();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 7.1 (RF-07): Eliminar un criterio en borrador remueve el criterio, recalcula suma de pesos y persiste.
    [Fact]
    public async Task EliminarCriterio_EnRubricaEnBorrador_RemueveCriterioYPersisteCambios()
    {
        // Arrange (Stub de lectura + Mock de unidad de trabajo)
        var rubrica = RubricaEvaluacionMother.EnBorrador();
        var primerCriterioId = rubrica.Criterios.OrderBy(c => c.Orden).First().Id;
        var repo = Substitute.For<IRubricaRepository>();
        repo.ObtenerParaActualizarPorIdAsync(rubrica.Id, Arg.Any<CancellationToken>())
            .Returns(rubrica);
        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
        var sut = CrearSutEliminar(repo: repo, uow: uow);
        var comando = new EliminarCriterioCommand(rubrica.Id, primerCriterioId);

        // Act
        var resultado = await sut.HandleAsync(comando, CancellationToken.None);

        // Assert
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
        resultado.Estado.Should().Be("BORRADOR");
        resultado.Criterios.Should().ContainSingle();
        resultado.SumaPesos.Should().Be(40.00m);
        resultado.DiferenciaPara100.Should().Be(60.00m);
    }

    // HU 7.1 (RF-07): Eliminar criterio de rúbrica inexistente falla con 404 sin persistir.
    [Fact]
    public async Task EliminarCriterio_CuandoRubricaNoExiste_LanzaRubricaNoEncontradaYNoPersiste()
    {
        // Arrange (Stub nulo tipado + Mock de unidad de trabajo)
        var rubricaId = UuidV7.Nuevo();
        var repo = Substitute.For<IRubricaRepository>();
        repo.ObtenerParaActualizarPorIdAsync(rubricaId, Arg.Any<CancellationToken>())
            .Returns((RubricaEvaluacion?)null);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSutEliminar(repo: repo, uow: uow);
        var comando = new EliminarCriterioCommand(rubricaId, UuidV7.Nuevo());

        // Act
        var accion = () => sut.HandleAsync(comando, CancellationToken.None);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<RubricaNoEncontradaException>()).Which;
        excepcion.Codigo.Should().Be(RubricaNoEncontradaException.CodigoError);
        excepcion.EstadoHttp.Should().Be(404);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 7.1 (RF-07): Eliminar criterio inexistente dentro de la rúbrica falla con 404 CRITERIO_NO_ENCONTRADO sin persistir.
    [Fact]
    public async Task EliminarCriterio_CuandoCriterioNoExiste_LanzaCriterioNoEncontradoYNoPersiste()
    {
        // Arrange (Stub con rúbrica en borrador + Mock de unidad de trabajo)
        var rubrica = RubricaEvaluacionMother.EnBorrador();
        var repo = Substitute.For<IRubricaRepository>();
        repo.ObtenerParaActualizarPorIdAsync(rubrica.Id, Arg.Any<CancellationToken>())
            .Returns(rubrica);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSutEliminar(repo: repo, uow: uow);
        var comando = new EliminarCriterioCommand(rubrica.Id, UuidV7.Nuevo());

        // Act
        var accion = () => sut.HandleAsync(comando, CancellationToken.None);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<CriterioNoEncontradoException>()).Which;
        excepcion.Codigo.Should().Be(CriterioNoEncontradoException.CodigoError);
        excepcion.EstadoHttp.Should().Be(404);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 7.1 (RF-07 / RN-POS-05): Eliminar criterio en rúbrica publicada rechaza con 409 RUBRICA_BLOQUEADA sin persistir.
    [Fact]
    public async Task EliminarCriterio_EnRubricaPublicada_LanzaRubricaBloqueadaYNoPersiste()
    {
        // Arrange (Stub con rúbrica publicada + Mock de unidad de trabajo)
        var rubrica = RubricaEvaluacionMother.Publicada();
        var criterioId = rubrica.Criterios.First().Id;
        var repo = Substitute.For<IRubricaRepository>();
        repo.ObtenerParaActualizarPorIdAsync(rubrica.Id, Arg.Any<CancellationToken>())
            .Returns(rubrica);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSutEliminar(repo: repo, uow: uow);
        var comando = new EliminarCriterioCommand(rubrica.Id, criterioId);

        // Act
        var accion = () => sut.HandleAsync(comando, CancellationToken.None);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<RubricaBloqueadaException>()).Which;
        excepcion.Codigo.Should().Be(RubricaBloqueadaException.CodigoError);
        excepcion.EstadoHttp.Should().Be(409);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 7.1 (RF-07): Identificadores vacíos al eliminar criterio fallan con VALIDACION_FALLIDA sin tocar usuario ni persistencia.
    [Theory]
    [MemberData(nameof(ComandosEliminarConGuidVacio))]
    public async Task EliminarCriterio_ConIdentificadoresVacios_LanzaValidacionFallidaYNoPersiste(
        Guid rubricaId,
        Guid criterioId)
    {
        // Arrange (Dummies de usuario y repositorio + Mock de unidad de trabajo)
        var usuarioDummy = Substitute.For<IUsuarioActual>();
        var repoDummy = Substitute.For<IRubricaRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSutEliminar(usuario: usuarioDummy, repo: repoDummy, uow: uow);
        var comando = new EliminarCriterioCommand(rubricaId, criterioId);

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

    // HU 7.1 (RF-07): Eliminar criterio sin usuario autenticado falla con 401 sin tocar repositorio ni guardar.
    [Fact]
    public async Task EliminarCriterio_SinUsuarioAutenticado_LanzaNoAutenticadoYNoPersiste()
    {
        // Arrange (Stub no autenticado + Dummy de repositorio + Mock de unidad de trabajo)
        var usuario = Substitute.For<IUsuarioActual>();
        usuario.EstaAutenticado.Returns(false);
        var repoDummy = Substitute.For<IRubricaRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSutEliminar(usuario: usuario, repo: repoDummy, uow: uow);
        var comando = new EliminarCriterioCommand(UuidV7.Nuevo(), UuidV7.Nuevo());

        // Act
        var accion = () => sut.HandleAsync(comando, CancellationToken.None);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<NoAutenticadoException>()).Which;
        excepcion.Codigo.Should().Be(NoAutenticadoException.CodigoError);
        excepcion.EstadoHttp.Should().Be(401);
        repoDummy.ReceivedCalls().Should().BeEmpty();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    public static TheoryData<Guid, Guid> ComandosEliminarConGuidVacio()
        => new()
        {
            { Guid.Empty, UuidV7.Nuevo() },
            { UuidV7.Nuevo(), Guid.Empty },
            { Guid.Empty, Guid.Empty }
        };
}
