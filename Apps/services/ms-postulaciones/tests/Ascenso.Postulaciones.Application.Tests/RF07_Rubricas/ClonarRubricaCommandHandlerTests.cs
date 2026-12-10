using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Application.Rubricas.Comandos.ClonarRubrica;
using Ascenso.Postulaciones.Application.Tests.Dobles;
using Ascenso.Postulaciones.Application.Tests.ObjectMothers;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Rubricas.Agregados;
using FluentAssertions;
using FluentValidation;
using NSubstitute;

namespace Ascenso.Postulaciones.Application.Tests.RF07_Rubricas;

// RF-07 (HU 7.3): Caso de uso ClonarRubricaCommandHandler — clonación de publicadas/bloqueadas, duplicidad 409 y no-persistencia.
public sealed class ClonarRubricaCommandHandlerTests
{
    private static readonly DateTimeOffset _fechaFija = new(2026, 11, 29, 15, 30, 0, TimeSpan.Zero);

    private static IUsuarioActual CrearUsuarioAutenticado(Guid? usuarioId = null)
    {
        var usuario = Substitute.For<IUsuarioActual>();
        usuario.EstaAutenticado.Returns(true);
        usuario.UsuarioId.Returns(usuarioId ?? UuidV7.Nuevo());
        return usuario;
    }

    private static ClonarRubricaCommandHandler CrearSut(
        IUsuarioActual? usuario = null,
        IRubricaRepository? repo = null,
        IUnitOfWork? uow = null) =>
        new(
            usuario ?? CrearUsuarioAutenticado(),
            repo ?? Substitute.For<IRubricaRepository>(),
            uow ?? Substitute.For<IUnitOfWork>(),
            new ClonarRubricaCommandValidator(),
            new FakeTimeProvider(_fechaFija));

    // HU 7.3 (RF-07 / RN-POS-05): Clonar una rúbrica publicada sin personalizaciones persiste borrador heredando programa y nombre.
    [Fact]
    public async Task ClonarRubrica_DesdePublicadaSinPersonalizacion_PersisteBorradorHeredandoProgramaYNombre()
    {
        // Arrange (Stubs de lectura/unicidad + Mocks de escritura)
        var origen = RubricaEvaluacionMother.Publicada(nombre: "Rúbrica Excelencia 2026-I");
        var convocatoriaDestinoId = UuidV7.Nuevo();
        var repo = Substitute.For<IRubricaRepository>();
        RubricaEvaluacion? agregada = null;
        repo.ObtenerPorIdAsync(origen.Id, Arg.Any<CancellationToken>()).Returns(origen);
        repo.ExistePorProgramaYConvocatoriaAsync(origen.ProgramaBecaId, convocatoriaDestinoId, Arg.Any<CancellationToken>())
            .Returns(false);
        repo.AgregarAsync(Arg.Do<RubricaEvaluacion>(r => agregada = r), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
        var sut = CrearSut(repo: repo, uow: uow);
        var comando = new ClonarRubricaCommand(origen.Id, convocatoriaDestinoId);

        // Act
        var resultado = await sut.HandleAsync(comando, CancellationToken.None);

        // Assert
        agregada.Should().NotBeNull();
        await repo.Received(1).AgregarAsync(agregada!, Arg.Any<CancellationToken>());
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
        resultado.Id.Should().Be(agregada!.Id);
        resultado.Id.Should().NotBe(origen.Id);
        resultado.RubricaOrigenClonadaId.Should().Be(origen.Id);
        resultado.ProgramaBecaId.Should().Be(origen.ProgramaBecaId);
        resultado.ConvocatoriaId.Should().Be(convocatoriaDestinoId);
        resultado.Nombre.Should().Be("Rúbrica Excelencia 2026-I");
        resultado.Estado.Should().Be("BORRADOR");
        resultado.SoloLectura.Should().BeFalse();
        resultado.FechaPublicacion.Should().BeNull();
        resultado.MotivoBloqueo.Should().BeNull();
        resultado.FechaBloqueo.Should().BeNull();
        resultado.Criterios.Should().HaveCount(origen.Criterios.Count);
        resultado.Criterios.Select(c => c.Id).Should().NotIntersectWith(origen.Criterios.Select(c => c.Id));
    }

    // HU 7.3 (RF-07 / RN-POS-05): Clonar una rúbrica bloqueada personalizando destino y nombre persiste borrador sin datos de bloqueo.
    [Fact]
    public async Task ClonarRubrica_DesdeBloqueadaConDestinoYNombrePersonalizado_PersisteBorradorLimpioConTrazabilidad()
    {
        // Arrange (Stubs de lectura/unicidad + Mocks de escritura)
        var origen = RubricaEvaluacionMother.Bloqueada(
            motivo: MotivoBloqueoRubrica.PrimeraCalificacion,
            nombre: "Rúbrica Base 2026-I");
        var programaDestinoId = UuidV7.Nuevo();
        var convocatoriaDestinoId = UuidV7.Nuevo();
        var repo = Substitute.For<IRubricaRepository>();
        RubricaEvaluacion? agregada = null;
        repo.ObtenerPorIdAsync(origen.Id, Arg.Any<CancellationToken>()).Returns(origen);
        repo.ExistePorProgramaYConvocatoriaAsync(programaDestinoId, convocatoriaDestinoId, Arg.Any<CancellationToken>())
            .Returns(false);
        repo.AgregarAsync(Arg.Do<RubricaEvaluacion>(r => agregada = r), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
        var sut = CrearSut(repo: repo, uow: uow);
        var comando = new ClonarRubricaCommand(
            origen.Id,
            convocatoriaDestinoId,
            programaDestinoId,
            "  Rúbrica Posgrado 2027-I  ");

        // Act
        var resultado = await sut.HandleAsync(comando, CancellationToken.None);

        // Assert
        agregada.Should().NotBeNull();
        await repo.Received(1).AgregarAsync(agregada!, Arg.Any<CancellationToken>());
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
        resultado.RubricaOrigenClonadaId.Should().Be(origen.Id);
        resultado.ProgramaBecaId.Should().Be(programaDestinoId);
        resultado.ConvocatoriaId.Should().Be(convocatoriaDestinoId);
        resultado.Nombre.Should().Be("Rúbrica Posgrado 2027-I");
        resultado.Estado.Should().Be("BORRADOR");
        resultado.SoloLectura.Should().BeFalse();
        resultado.MotivoBloqueo.Should().BeNull();
        resultado.FechaBloqueo.Should().BeNull();
    }

    // HU 7.3 (RF-07): Clonar con datos inválidos falla con VALIDACION_FALLIDA sin tocar usuario ni persistencia.
    [Fact]
    public async Task ClonarRubrica_ConEntradaInvalida_LanzaValidacionFallidaYNoPersiste()
    {
        // Arrange (Dummies de usuario y repositorio + Mock de unidad de trabajo)
        var usuarioDummy = Substitute.For<IUsuarioActual>();
        var repoDummy = Substitute.For<IRubricaRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(usuario: usuarioDummy, repo: repoDummy, uow: uow);
        var comando = new ClonarRubricaCommand(Guid.Empty, UuidV7.Nuevo());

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

    // HU 7.3 (RF-07): Clonar sin usuario autenticado rechaza con 401 sin consultar repositorio ni guardar.
    [Fact]
    public async Task ClonarRubrica_SinUsuarioAutenticado_LanzaNoAutenticadoYNoPersiste()
    {
        // Arrange (Stub no autenticado + Dummy de repositorio + Mock de unidad de trabajo)
        var usuario = Substitute.For<IUsuarioActual>();
        usuario.EstaAutenticado.Returns(false);
        var repoDummy = Substitute.For<IRubricaRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(usuario: usuario, repo: repoDummy, uow: uow);
        var comando = new ClonarRubricaCommand(UuidV7.Nuevo(), UuidV7.Nuevo());

        // Act
        var accion = () => sut.HandleAsync(comando, CancellationToken.None);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<NoAutenticadoException>()).Which;
        excepcion.Codigo.Should().Be(NoAutenticadoException.CodigoError);
        excepcion.EstadoHttp.Should().Be(401);
        repoDummy.ReceivedCalls().Should().BeEmpty();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 7.3 (RF-07): Clonar una rúbrica origen inexistente falla con 404 sin persistir.
    [Fact]
    public async Task ClonarRubrica_CuandoOrigenNoExiste_LanzaRubricaNoEncontradaYNoPersiste()
    {
        // Arrange (Stub nulo tipado + Mocks de escritura)
        var origenId = UuidV7.Nuevo();
        var repo = Substitute.For<IRubricaRepository>();
        repo.ObtenerPorIdAsync(origenId, Arg.Any<CancellationToken>())
            .Returns((RubricaEvaluacion?)null);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(repo: repo, uow: uow);
        var comando = new ClonarRubricaCommand(origenId, UuidV7.Nuevo());

        // Act
        var accion = () => sut.HandleAsync(comando, CancellationToken.None);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<RubricaNoEncontradaException>()).Which;
        excepcion.Codigo.Should().Be(RubricaNoEncontradaException.CodigoError);
        excepcion.EstadoHttp.Should().Be(404);
        await repo.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 7.3 (RF-07 / Precedencia): Clonar un borrador falla con 422 origen no clonable incluso si el destino ya tiene rúbrica.
    [Fact]
    public async Task ClonarRubrica_CuandoOrigenEsBorradorAunConDestinoExistente_PriorizaOrigenNoClonableYNoPersiste()
    {
        // Arrange (Stub con borrador y destino ocupado + Mocks de escritura)
        var origen = RubricaEvaluacionMother.EnBorrador();
        var repo = Substitute.For<IRubricaRepository>();
        repo.ObtenerPorIdAsync(origen.Id, Arg.Any<CancellationToken>()).Returns(origen);
        repo.ExistePorProgramaYConvocatoriaAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(true);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(repo: repo, uow: uow);
        var comando = new ClonarRubricaCommand(origen.Id, origen.ConvocatoriaId, origen.ProgramaBecaId);

        // Act
        var accion = () => sut.HandleAsync(comando, CancellationToken.None);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<RubricaOrigenNoClonableException>()).Which;
        excepcion.Codigo.Should().Be(RubricaOrigenNoClonableException.CodigoError);
        excepcion.EstadoHttp.Should().Be(422);
        await repo.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 7.3 (RF-07 / RN-POS-05): Clonar hacia un programa y convocatoria que ya poseen rúbrica falla con 409 sin persistir.
    [Fact]
    public async Task ClonarRubrica_CuandoDestinoYaTieneRubrica_LanzaRubricaDuplicadaYNoPersiste()
    {
        // Arrange (Stub con origen publicada y destino ocupado + Mocks de escritura)
        var origen = RubricaEvaluacionMother.Publicada();
        var convocatoriaDestinoId = UuidV7.Nuevo();
        var repo = Substitute.For<IRubricaRepository>();
        repo.ObtenerPorIdAsync(origen.Id, Arg.Any<CancellationToken>()).Returns(origen);
        repo.ExistePorProgramaYConvocatoriaAsync(origen.ProgramaBecaId, convocatoriaDestinoId, Arg.Any<CancellationToken>())
            .Returns(true);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(repo: repo, uow: uow);
        var comando = new ClonarRubricaCommand(origen.Id, convocatoriaDestinoId);

        // Act
        var accion = () => sut.HandleAsync(comando, CancellationToken.None);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<RubricaDuplicadaException>()).Which;
        excepcion.Codigo.Should().Be(RubricaDuplicadaException.CodigoError);
        excepcion.EstadoHttp.Should().Be(409);
        await repo.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }
}
