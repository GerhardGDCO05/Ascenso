using Ascenso.Postulaciones.Application.Consolidacion.Comandos.RevisarDiscrepanciaConsolidacion;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Application.Tests.Dobles;
using Ascenso.Postulaciones.Application.Tests.ObjectMothers;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Consolidacion.Agregados;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using FluentAssertions;
using FluentValidation;
using NSubstitute;

namespace Ascenso.Postulaciones.Application.Tests.RF09_Consolidacion;

// RF-09 (HU 9.1): Caso de uso RevisarDiscrepanciaConsolidacionCommandHandler — validación, auditoría de revisión y no-persistencia en errores.
public sealed class RevisarDiscrepanciaConsolidacionCommandHandlerTests
{
    private static readonly DateTimeOffset _ahora =
        new(2026, 11, 26, 14, 30, 0, TimeSpan.Zero);

    private const string ComentarioValido =
        "Se contrastaron las dos evaluaciones y se validó la diferencia de criterio.";

    private static RevisarDiscrepanciaConsolidacionCommandHandler CrearSut(
        IUsuarioActual? usuario = null,
        IResultadoConsolidadoRepository? resultadoRepo = null,
        IUnitOfWork? uow = null)
    {
        if (uow is null)
        {
            uow = Substitute.For<IUnitOfWork>();
            uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
        }

        return new RevisarDiscrepanciaConsolidacionCommandHandler(
            usuario ?? ResultadoConsolidadoMother.UsuarioAutenticado(),
            resultadoRepo ?? Substitute.For<IResultadoConsolidadoRepository>(),
            uow,
            new RevisarDiscrepanciaConsolidacionCommandValidator(),
            new FakeTimeProvider(_ahora));
    }

    // HU 9.1 (RF-09): Revisar discrepancia con comentario válido recorta texto, registra actor/fecha UTC y guarda cambios.
    [Fact]
    public async Task RevisarDiscrepancia_ConSolicitudValida_MarcaRevisadaYPersiste()
    {
        // Arrange (Stub repositorio + Mock UoW)
        using var cts = new CancellationTokenSource();
        var postulacionId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var agregado = ResultadoConsolidadoMother.ProvisionalConDiscrepancia(postulacionId: postulacionId);

        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        resultadoRepo.ObtenerParaActualizarPorPostulacionAsync(postulacionId, cts.Token)
            .Returns(agregado);
        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(cts.Token).Returns(1);

        var sut = CrearSut(
            usuario: ResultadoConsolidadoMother.UsuarioAutenticado(coordinadorId),
            resultadoRepo: resultadoRepo,
            uow: uow);

        // Act
        var resultado = await sut.HandleAsync(
            new RevisarDiscrepanciaConsolidacionCommand(postulacionId, $"  {ComentarioValido}  "),
            cts.Token);

        // Assert
        resultado.DiscrepanciaRevisada.Should().BeTrue();
        resultado.ComentarioRevisionDiscrepancia.Should().Be(ComentarioValido);
        resultado.RevisadoPorUsuarioId.Should().Be(coordinadorId);
        resultado.FechaRevisionDiscrepancia.Should().Be(_ahora);
        resultado.Version.Should().Be(2);
        await uow.Received(1).GuardarCambiosAsync(cts.Token);
    }

    // HU 9.1 (RF-09): PostulacionId vacío falla validación sin tocar persistencia.
    [Fact]
    public async Task RevisarDiscrepancia_ConPostulacionIdVacio_LanzaValidacionYNoPersiste()
    {
        // Arrange (Dummy repo + Mock UoW)
        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(resultadoRepo: resultadoRepo, uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new RevisarDiscrepanciaConsolidacionCommand(Guid.Empty, ComentarioValido));

        // Assert
        await accion.Should().ThrowAsync<ValidationException>();
        resultadoRepo.ReceivedCalls().Should().BeEmpty();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 9.1 (RF-09): Comentario inválido dispara ValidationException con COMENTARIO_REVISION_REQUERIDO y no persiste.
    [Theory]
    [InlineData("")]
    [InlineData("         ")]
    [InlineData("Corto")]
    [InlineData("   123456789   ")]
    public async Task RevisarDiscrepancia_ConComentarioInvalido_LanzaValidacionConCodigoContractualYNoPersiste(
        string comentarioInvalido)
    {
        // Arrange (Mock UoW)
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new RevisarDiscrepanciaConsolidacionCommand(UuidV7.Nuevo(), comentarioInvalido));

        // Assert
        var ex = await accion.Should().ThrowAsync<ValidationException>();
        ex.Which.Errors.Should()
            .Contain(e => e.ErrorCode == ComentarioRevisionDiscrepanciaInvalidoException.CodigoError);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 9.1 (RF-09): Comentario mayor a 1000 caracteres falla validación sin persistir.
    [Fact]
    public async Task RevisarDiscrepancia_ConComentarioMayorAMilCaracteres_LanzaValidacionYNoPersiste()
    {
        // Arrange (Mock UoW)
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(uow: uow);
        var comando = new RevisarDiscrepanciaConsolidacionCommand(
            UuidV7.Nuevo(),
            new string('A', ResultadoConsolidadoRanking.LongitudMaximaComentarioRevision + 1));

        // Act
        var accion = () => sut.HandleAsync(comando);

        // Assert
        var ex = await accion.Should().ThrowAsync<ValidationException>();
        ex.Which.Errors.Should()
            .Contain(e => e.ErrorCode == ComentarioRevisionDiscrepanciaInvalidoException.CodigoError);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 9.1 (RF-09): Usuario no autenticado lanza NoAutenticadoException sin persistir.
    [Fact]
    public async Task RevisarDiscrepancia_SinUsuarioAutenticado_LanzaNoAutenticadoYNoPersiste()
    {
        // Arrange (Stub usuario no autenticado + Mock UoW)
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(usuario: ResultadoConsolidadoMother.UsuarioNoAutenticado(), uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new RevisarDiscrepanciaConsolidacionCommand(UuidV7.Nuevo(), ComentarioValido));

        // Assert
        await accion.Should().ThrowAsync<NoAutenticadoException>();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 9.1 (RF-09): Si no existe resultado consolidado para la postulación lanza ResultadoConsolidadoNoEncontradoException (404).
    [Fact]
    public async Task RevisarDiscrepancia_CuandoNoExisteResultado_LanzaNoEncontradoYNoPersiste()
    {
        // Arrange (Stub repositorio devuelve null + Mock UoW)
        var postulacionId = UuidV7.Nuevo();
        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        resultadoRepo.ObtenerParaActualizarPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns((ResultadoConsolidadoRanking?)null);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(resultadoRepo: resultadoRepo, uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new RevisarDiscrepanciaConsolidacionCommand(postulacionId, ComentarioValido));

        // Assert
        await accion.Should()
            .ThrowAsync<ResultadoConsolidadoNoEncontradoException>()
            .Where(ex => ex.Codigo == "RESULTADO_CONSOLIDADO_NO_ENCONTRADO" && ex.EstadoHttp == 404);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 9.1 (RF-09): Si el resultado no tiene alerta de discrepancia lanza DiscrepanciaNoDetectadaException (422) sin persistir.
    [Fact]
    public async Task RevisarDiscrepancia_SinAlertaActiva_LanzaDiscrepanciaNoDetectadaYNoPersiste()
    {
        // Arrange (Stub con resultado sin alerta + Mock UoW)
        var postulacionId = UuidV7.Nuevo();
        var agregado = ResultadoConsolidadoMother.Provisional(postulacionId: postulacionId);
        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        resultadoRepo.ObtenerParaActualizarPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns(agregado);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(resultadoRepo: resultadoRepo, uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new RevisarDiscrepanciaConsolidacionCommand(postulacionId, ComentarioValido));

        // Assert
        await accion.Should()
            .ThrowAsync<DiscrepanciaNoDetectadaException>()
            .Where(ex => ex.Codigo == "DISCREPANCIA_NO_DETECTADA" && ex.EstadoHttp == 422);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 9.1 (RF-09): Si la discrepancia ya fue revisada lanza DiscrepanciaYaRevisadaException (409) sin persistir.
    [Fact]
    public async Task RevisarDiscrepancia_CuandoYaFueRevisada_LanzaDiscrepanciaYaRevisadaYNoPersiste()
    {
        // Arrange (Stub con discrepancia ya revisada + Mock UoW)
        var postulacionId = UuidV7.Nuevo();
        var agregado = ResultadoConsolidadoMother.ProvisionalConDiscrepanciaRevisada(postulacionId: postulacionId);
        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        resultadoRepo.ObtenerParaActualizarPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns(agregado);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(resultadoRepo: resultadoRepo, uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new RevisarDiscrepanciaConsolidacionCommand(postulacionId, ComentarioValido));

        // Assert
        await accion.Should()
            .ThrowAsync<DiscrepanciaYaRevisadaException>()
            .Where(ex => ex.Codigo == "DISCREPANCIA_YA_REVISADA" && ex.EstadoHttp == 409);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 9.1 (RF-09 / HU 9.2): Si el ranking ya está CONFIRMADO lanza RankingYaConfirmadoException (409) sin persistir.
    [Fact]
    public async Task RevisarDiscrepancia_CuandoRankingEstaConfirmado_LanzaRankingYaConfirmadoYNoPersiste()
    {
        // Arrange (Stub con agregado real en estado Confirmado + Mock UoW)
        var postulacionId = UuidV7.Nuevo();
        var agregado = ResultadoConsolidadoMother.ConfirmadoConDetalle(
            postulacionId: postulacionId, conDiscrepancia: true);
        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        resultadoRepo.ObtenerParaActualizarPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns(agregado);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(resultadoRepo: resultadoRepo, uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new RevisarDiscrepanciaConsolidacionCommand(postulacionId, ComentarioValido));

        // Assert
        await accion.Should()
            .ThrowAsync<RankingYaConfirmadoException>()
            .Where(ex => ex.Codigo == "RANKING_YA_CONFIRMADO" && ex.EstadoHttp == 409);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }
}
