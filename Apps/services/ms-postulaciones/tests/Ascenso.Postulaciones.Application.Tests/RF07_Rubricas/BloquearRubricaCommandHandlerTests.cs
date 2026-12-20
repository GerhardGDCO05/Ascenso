using Ascenso.Postulaciones.Application.Rubricas.Comandos.BloquearRubrica;
using Ascenso.Postulaciones.Application.Tests.Dobles;
using Ascenso.Postulaciones.Application.Tests.ObjectMothers;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Rubricas.Agregados;
using FluentAssertions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Ascenso.Postulaciones.Application.Tests.RF07_Rubricas;

// RF-07 (HU 7.2): Caso de uso interno BloquearRubricaCommandHandler — UsuarioSistema, idempotencia y resolución de concurrencia C1.
public sealed class BloquearRubricaCommandHandlerTests
{
    private static readonly DateTimeOffset _fechaFija = new(2026, 11, 29, 15, 30, 0, TimeSpan.Zero);

    private static BloquearRubricaCommandHandler CrearSut(
        IRubricaRepository? repo = null,
        IUnitOfWork? uow = null) =>
        new(
            repo ?? Substitute.For<IRubricaRepository>(),
            uow ?? Substitute.For<IUnitOfWork>(),
            new FakeTimeProvider(_fechaFija));

    // HU 7.2 (RF-07 / RN-POS-05): Bloquear una rúbrica publicada persiste BLOQUEADA con actor UsuarioSistema y fecha del reloj.
    [Theory]
    [InlineData(MotivoBloqueoRubrica.InicioEvaluacion, "INICIO_EVALUACION")]
    [InlineData(MotivoBloqueoRubrica.PrimeraCalificacion, "PRIMERA_CALIFICACION")]
    public async Task BloquearRubrica_PublicadaConMotivoValido_PersisteBloqueadaConUsuarioSistema(
        MotivoBloqueoRubrica motivo,
        string codigoMotivoEsperado)
    {
        // Arrange (Stub de lectura + Mock de unidad de trabajo)
        var rubrica = RubricaEvaluacionMother.Publicada();
        var repo = Substitute.For<IRubricaRepository>();
        repo.ObtenerParaActualizarPorIdAsync(rubrica.Id, Arg.Any<CancellationToken>())
            .Returns(rubrica);
        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
        var sut = CrearSut(repo: repo, uow: uow);

        // Act
        var resultado = await sut.HandleAsync(new BloquearRubricaCommand(rubrica.Id, motivo), CancellationToken.None);

        // Assert
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
        rubrica.UsuarioModificacionId.Should().Be(UsuarioSistema.Id);
        resultado.Estado.Should().Be("BLOQUEADA");
        resultado.MotivoBloqueo.Should().Be(codigoMotivoEsperado);
        resultado.FechaBloqueo.Should().Be(_fechaFija);
        resultado.SoloLectura.Should().BeTrue();
    }

    // HU 7.2 (RF-07 / RN-POS-05): Bloquear una rúbrica ya bloqueada responde de forma idempotente sin guardar cambios.
    [Fact]
    public async Task BloquearRubrica_CuandoYaEstaBloqueada_RetornaBloqueoOriginalSinGuardar()
    {
        // Arrange (Stub con rúbrica bloqueada + Mock de unidad de trabajo para verificar no-persistencia)
        var fechaBloqueoOriginal = new DateTimeOffset(2026, 11, 21, 16, 0, 0, TimeSpan.Zero);
        var rubrica = RubricaEvaluacionMother.Bloqueada(
            motivo: MotivoBloqueoRubrica.InicioEvaluacion,
            fechaBloqueo: fechaBloqueoOriginal);
        var repo = Substitute.For<IRubricaRepository>();
        repo.ObtenerParaActualizarPorIdAsync(rubrica.Id, Arg.Any<CancellationToken>())
            .Returns(rubrica);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(repo: repo, uow: uow);

        // Act
        var resultado = await sut.HandleAsync(
            new BloquearRubricaCommand(rubrica.Id, MotivoBloqueoRubrica.PrimeraCalificacion),
            CancellationToken.None);

        // Assert
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
        resultado.Estado.Should().Be("BLOQUEADA");
        resultado.MotivoBloqueo.Should().Be("INICIO_EVALUACION");
        resultado.FechaBloqueo.Should().Be(fechaBloqueoOriginal);
        resultado.SoloLectura.Should().BeTrue();
    }

    // HU 7.2 (RF-07): Bloquear una rúbrica inexistente falla con 404 sin persistir.
    [Fact]
    public async Task BloquearRubrica_CuandoRubricaNoExiste_LanzaRubricaNoEncontradaYNoPersiste()
    {
        // Arrange (Stub nulo tipado + Mock de unidad de trabajo)
        var rubricaId = UuidV7.Nuevo();
        var repo = Substitute.For<IRubricaRepository>();
        repo.ObtenerParaActualizarPorIdAsync(rubricaId, Arg.Any<CancellationToken>())
            .Returns((RubricaEvaluacion?)null);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(repo: repo, uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new BloquearRubricaCommand(rubricaId, MotivoBloqueoRubrica.InicioEvaluacion),
            CancellationToken.None);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<RubricaNoEncontradaException>()).Which;
        excepcion.Codigo.Should().Be(RubricaNoEncontradaException.CodigoError);
        excepcion.EstadoHttp.Should().Be(404);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 7.2 (RF-07 / RN-POS-05): Bloquear una rúbrica en borrador falla con 409 RUBRICA_NO_PUBLICADA sin persistir.
    [Fact]
    public async Task BloquearRubrica_CuandoRubricaEstaEnBorrador_LanzaRubricaNoPublicadaYNoPersiste()
    {
        // Arrange (Stub con borrador + Mock de unidad de trabajo)
        var rubrica = RubricaEvaluacionMother.EnBorrador();
        var repo = Substitute.For<IRubricaRepository>();
        repo.ObtenerParaActualizarPorIdAsync(rubrica.Id, Arg.Any<CancellationToken>())
            .Returns(rubrica);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(repo: repo, uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new BloquearRubricaCommand(rubrica.Id, MotivoBloqueoRubrica.InicioEvaluacion),
            CancellationToken.None);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<RubricaNoPublicadaException>()).Which;
        excepcion.Codigo.Should().Be(RubricaNoPublicadaException.CodigoError);
        excepcion.EstadoHttp.Should().Be(409);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 7.2 (RF-07 / C1): Ante conflicto de concurrencia con relectura BLOQUEADA, descarta el ChangeTracker y retorna el bloqueo ganador.
    [Fact]
    public async Task BloquearRubrica_AnteConflictoConcurrenciaConRelecturaBloqueada_DescartaCambiosYRetornaGanador()
    {
        // Arrange (Stub de lectura y relectura ganadora + Stub de conflicto en UoW + Mock de limpieza en repositorio)
        var rubricaObsoleta = RubricaEvaluacionMother.Publicada();
        var fechaGanadora = new DateTimeOffset(2026, 11, 29, 15, 29, 55, TimeSpan.Zero);
        var rubricaGanadora = RubricaEvaluacionMother.Bloqueada(
            motivo: MotivoBloqueoRubrica.InicioEvaluacion,
            fechaBloqueo: fechaGanadora);
        var repo = Substitute.For<IRubricaRepository>();
        repo.ObtenerParaActualizarPorIdAsync(rubricaObsoleta.Id, Arg.Any<CancellationToken>())
            .Returns(rubricaObsoleta);
        repo.ObtenerPorIdAsync(rubricaObsoleta.Id, Arg.Any<CancellationToken>())
            .Returns(rubricaGanadora);
        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(new ExcepcionConflictoConcurrencia("Conflicto concurrente."));
        var sut = CrearSut(repo: repo, uow: uow);

        // Act
        var resultado = await sut.HandleAsync(
            new BloquearRubricaCommand(rubricaObsoleta.Id, MotivoBloqueoRubrica.PrimeraCalificacion),
            CancellationToken.None);

        // Assert
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
        repo.Received(1).DescartarCambiosPendientes(rubricaObsoleta);
        resultado.Estado.Should().Be("BLOQUEADA");
        resultado.MotivoBloqueo.Should().Be("INICIO_EVALUACION");
        resultado.FechaBloqueo.Should().Be(fechaGanadora);
        resultado.SoloLectura.Should().BeTrue();
    }

    // HU 7.2 (RF-07 / C1): Si tras conflicto de concurrencia la relectura sigue PUBLICADA, limpia ChangeTracker y propaga 409.
    [Fact]
    public async Task BloquearRubrica_AnteConflictoConcurrenciaConRelecturaPublicada_DescartaCambiosYPropagaConflicto()
    {
        // Arrange (Stub con relectura publicada + Stub de conflicto en UoW + Mock de limpieza)
        var rubricaObsoleta = RubricaEvaluacionMother.Publicada();
        var rubricaReleida = RubricaEvaluacionMother.Publicada();
        var conflicto = new ExcepcionConflictoConcurrencia("Conflicto ajeno al bloqueo.");
        var repo = Substitute.For<IRubricaRepository>();
        repo.ObtenerParaActualizarPorIdAsync(rubricaObsoleta.Id, Arg.Any<CancellationToken>())
            .Returns(rubricaObsoleta);
        repo.ObtenerPorIdAsync(rubricaObsoleta.Id, Arg.Any<CancellationToken>())
            .Returns(rubricaReleida);
        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).ThrowsAsync(conflicto);
        var sut = CrearSut(repo: repo, uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new BloquearRubricaCommand(rubricaObsoleta.Id, MotivoBloqueoRubrica.InicioEvaluacion),
            CancellationToken.None);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<ExcepcionConflictoConcurrencia>()).Which;
        excepcion.Should().BeSameAs(conflicto);
        excepcion.EstadoHttp.Should().Be(409);
        repo.Received(1).DescartarCambiosPendientes(rubricaObsoleta);
    }

    // HU 7.2 (RF-07 / C1): Si tras conflicto de concurrencia la relectura retorna null, limpia ChangeTracker y propaga 409.
    [Fact]
    public async Task BloquearRubrica_AnteConflictoConcurrenciaConRelecturaNula_DescartaCambiosYPropagaConflicto()
    {
        // Arrange (Stub con relectura nula tipada + Stub de conflicto en UoW + Mock de limpieza)
        var rubricaObsoleta = RubricaEvaluacionMother.Publicada();
        var conflicto = new ExcepcionConflictoConcurrencia("Registro ausente al releer.");
        var repo = Substitute.For<IRubricaRepository>();
        repo.ObtenerParaActualizarPorIdAsync(rubricaObsoleta.Id, Arg.Any<CancellationToken>())
            .Returns(rubricaObsoleta);
        repo.ObtenerPorIdAsync(rubricaObsoleta.Id, Arg.Any<CancellationToken>())
            .Returns((RubricaEvaluacion?)null);
        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).ThrowsAsync(conflicto);
        var sut = CrearSut(repo: repo, uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new BloquearRubricaCommand(rubricaObsoleta.Id, MotivoBloqueoRubrica.InicioEvaluacion),
            CancellationToken.None);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<ExcepcionConflictoConcurrencia>()).Which;
        excepcion.Should().BeSameAs(conflicto);
        excepcion.EstadoHttp.Should().Be(409);
        repo.Received(1).DescartarCambiosPendientes(rubricaObsoleta);
    }
}
