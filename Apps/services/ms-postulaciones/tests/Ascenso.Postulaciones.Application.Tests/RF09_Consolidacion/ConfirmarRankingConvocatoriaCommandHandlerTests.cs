using Ascenso.Postulaciones.Application.Consolidacion.Comandos.ConfirmarRankingConvocatoria;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Application.ListaEspera.Interfaces;
using Ascenso.Postulaciones.Application.Tests.Dobles;
using Ascenso.Postulaciones.Application.Tests.ObjectMothers;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Consolidacion.Agregados;
using Ascenso.Postulaciones.Domain.Consolidacion.ObjetosValor;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Evaluaciones.ObjetosValor;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using FluentAssertions;
using FluentValidation;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Ascenso.Postulaciones.Application.Tests.RF09_Consolidacion;

// RF-09 (HU 9.2): Caso de uso ConfirmarRankingConvocatoriaCommandHandler — precondiciones, ventana cerrada, fail-closed MS-PRG y confirmación atómica.
public sealed class ConfirmarRankingConvocatoriaCommandHandlerTests
{
    private static readonly DateTimeOffset _inicioRevision =
        ResultadoConsolidadoMother.InicioRevisionPorDefecto;

    private static readonly DateTimeOffset _cierreRevision =
        ResultadoConsolidadoMother.CierreRevisionPorDefecto;

    private static readonly DateTimeOffset _ahoraCerrado =
        new(2026, 11, 26, 14, 0, 0, TimeSpan.Zero);

    private static ConfirmarRankingConvocatoriaCommandHandler CrearSut(
        IUsuarioActual? usuario = null,
        IRankingConvocatoriaRepository? rankingRepo = null,
        IConsultaEstadoEvaluacionesConvocatoriaRepository? consultaEstadoRepo = null,
        IConvocatoriaEvaluacionClient? convocatoriaClient = null,
        IDisponibilidadRankingClient? disponibilidadClient = null,
        IProveedorMontoEstimadoBeca? proveedorMonto = null,
        IGeneradorListaEsperaRanking? generadorListaEspera = null,
        IUnitOfWork? uow = null)
        => new(
            usuario ?? ResultadoConsolidadoMother.UsuarioAutenticado(),
            rankingRepo ?? Substitute.For<IRankingConvocatoriaRepository>(),
            consultaEstadoRepo ?? Substitute.For<IConsultaEstadoEvaluacionesConvocatoriaRepository>(),
            convocatoriaClient ?? Substitute.For<IConvocatoriaEvaluacionClient>(),
            disponibilidadClient ?? Substitute.For<IDisponibilidadRankingClient>(),
            proveedorMonto ?? Substitute.For<IProveedorMontoEstimadoBeca>(),
            generadorListaEspera ?? Substitute.For<IGeneradorListaEsperaRanking>(),
            uow ?? Substitute.For<IUnitOfWork>(),
            new ConfirmarRankingConvocatoriaCommandValidator(),
            new FakeTimeProvider(_ahoraCerrado));

    private static (
        IRankingConvocatoriaRepository RankingRepo,
        IConsultaEstadoEvaluacionesConvocatoriaRepository EstadoRepo,
        IConvocatoriaEvaluacionClient ConvocatoriaClient) CrearStubsPrecondicionesBase(
        Guid convocatoriaId,
        IReadOnlyList<ResultadoConsolidadoRanking> resultados)
    {
        var rankingRepo = Substitute.For<IRankingConvocatoriaRepository>();
        rankingRepo.ListarParaConfirmarPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(resultados);

        var estadoRepo = Substitute.For<IConsultaEstadoEvaluacionesConvocatoriaRepository>();
        estadoRepo.ExistenEvaluacionesPendientesOSinConsolidarAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(false);

        var convocatoriaClient = Substitute.For<IConvocatoriaEvaluacionClient>();
        convocatoriaClient.ObtenerVentanaRevisionAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(new VentanaRevisionConvocatoria(
                convocatoriaId,
                EstadoConvocatoriaExterna.Cerrada,
                _inicioRevision,
                _cierreRevision));

        return (rankingRepo, estadoRepo, convocatoriaClient);
    }

    // HU 9.2 (RF-09): ConvocatoriaId vacío falla validación con RANKING_INVALIDO sin persistir.
    [Fact]
    public async Task ConfirmarRanking_ConConvocatoriaIdVacio_LanzaValidacionYNoPersiste()
    {
        // Arrange (Dummy repo + Mock UoW)
        var rankingRepo = Substitute.For<IRankingConvocatoriaRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(rankingRepo: rankingRepo, uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new ConfirmarRankingConvocatoriaCommand(Guid.Empty));

        // Assert
        var ex = await accion.Should().ThrowAsync<ValidationException>();
        ex.Which.Errors.Should().OnlyContain(e => e.ErrorCode == RankingInvalidoException.CodigoError);
        rankingRepo.ReceivedCalls().Should().BeEmpty();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 9.2 (RF-09): Sin usuario autenticado rechaza con NoAutenticadoException sin consultar ni persistir.
    [Fact]
    public async Task ConfirmarRanking_SinUsuarioAutenticado_LanzaNoAutenticadoYNoPersiste()
    {
        // Arrange (Stub no autenticado + Dummy repo + Mock UoW)
        var rankingRepo = Substitute.For<IRankingConvocatoriaRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            usuario: ResultadoConsolidadoMother.UsuarioNoAutenticado(),
            rankingRepo: rankingRepo,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new ConfirmarRankingConvocatoriaCommand(UuidV7.Nuevo()));

        // Assert
        await accion.Should().ThrowAsync<NoAutenticadoException>();
        rankingRepo.ReceivedCalls().Should().BeEmpty();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 9.2 (RF-09): Sin resultados consolidados rechaza con RankingSinResultadosConsolidadosException (422).
    [Fact]
    public async Task ConfirmarRanking_SinResultadosConsolidados_LanzaSinResultadosYNoPersiste()
    {
        // Arrange (Stub lista vacía + Mock UoW)
        var convocatoriaId = UuidV7.Nuevo();
        var rankingRepo = Substitute.For<IRankingConvocatoriaRepository>();
        rankingRepo.ListarParaConfirmarPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns([]);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(rankingRepo: rankingRepo, uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new ConfirmarRankingConvocatoriaCommand(convocatoriaId));

        // Assert
        await accion.Should()
            .ThrowAsync<RankingSinResultadosConsolidadosException>()
            .Where(ex => ex.Codigo == "RANKING_SIN_RESULTADOS" && ex.EstadoHttp == 422);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 9.2 (RF-09): Si algún resultado ya está CONFIRMADO rechaza con RankingYaConfirmadoException (409) sin continuar.
    [Fact]
    public async Task ConfirmarRanking_CuandoAlgunResultadoEstaConfirmado_LanzaRankingYaConfirmadoYNoPersiste()
    {
        // Arrange (Stub con resultado ya confirmado + Dummy estadoRepo + Mock UoW)
        var convocatoriaId = UuidV7.Nuevo();
        var confirmado = ResultadoConsolidadoMother.Confirmado(convocatoriaId: convocatoriaId);
        var rankingRepo = Substitute.For<IRankingConvocatoriaRepository>();
        rankingRepo.ListarParaConfirmarPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns([confirmado]);
        var estadoRepo = Substitute.For<IConsultaEstadoEvaluacionesConvocatoriaRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(rankingRepo: rankingRepo, consultaEstadoRepo: estadoRepo, uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new ConfirmarRankingConvocatoriaCommand(convocatoriaId));

        // Assert
        await accion.Should()
            .ThrowAsync<RankingYaConfirmadoException>()
            .Where(ex => ex.Codigo == "RANKING_YA_CONFIRMADO" && ex.EstadoHttp == 409);
        estadoRepo.ReceivedCalls().Should().BeEmpty();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 9.2 (RF-09): Si existen evaluaciones pendientes o sin consolidar rechaza con EvaluacionesPendientesParaConsolidarException (409).
    [Fact]
    public async Task ConfirmarRanking_ConEvaluacionesPendientesOSinConsolidar_LanzaEvaluacionesPendientesYNoPersiste()
    {
        // Arrange (Stubs con pendientes=true + Dummy convocatoriaClient + Mock UoW)
        var convocatoriaId = UuidV7.Nuevo();
        var r1 = ResultadoConsolidadoMother.Provisional(convocatoriaId: convocatoriaId);
        var rankingRepo = Substitute.For<IRankingConvocatoriaRepository>();
        rankingRepo.ListarParaConfirmarPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns([r1]);
        var estadoRepo = Substitute.For<IConsultaEstadoEvaluacionesConvocatoriaRepository>();
        estadoRepo.ExistenEvaluacionesPendientesOSinConsolidarAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(true);
        var convocatoriaClient = Substitute.For<IConvocatoriaEvaluacionClient>();
        var uow = Substitute.For<IUnitOfWork>();

        var sut = CrearSut(
            rankingRepo: rankingRepo,
            consultaEstadoRepo: estadoRepo,
            convocatoriaClient: convocatoriaClient,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new ConfirmarRankingConvocatoriaCommand(convocatoriaId));

        // Assert
        await accion.Should()
            .ThrowAsync<EvaluacionesPendientesParaConsolidarException>()
            .Where(ex => ex.Codigo == "EVALUACIONES_PENDIENTES" && ex.EstadoHttp == 409);
        convocatoriaClient.ReceivedCalls().Should().BeEmpty();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 9.2 (RF-09): Convocatoria inexistente al consultar ventana de revisión lanza ConvocatoriaNoEncontradaException (404).
    [Fact]
    public async Task ConfirmarRanking_CuandoVentanaEsNula_LanzaConvocatoriaNoEncontradaYNoPersiste()
    {
        // Arrange (Stub ventana null + Mock UoW)
        var convocatoriaId = UuidV7.Nuevo();
        var r1 = ResultadoConsolidadoMother.Provisional(convocatoriaId: convocatoriaId);
        var (rankingRepo, estadoRepo, convocatoriaClient) = CrearStubsPrecondicionesBase(convocatoriaId, [r1]);
        convocatoriaClient.ObtenerVentanaRevisionAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns((VentanaRevisionConvocatoria?)null);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            rankingRepo: rankingRepo,
            consultaEstadoRepo: estadoRepo,
            convocatoriaClient: convocatoriaClient,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new ConfirmarRankingConvocatoriaCommand(convocatoriaId));

        // Assert
        await accion.Should().ThrowAsync<ConvocatoriaNoEncontradaException>();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 9.2 (RF-09): Convocatoria cancelada bloquea confirmación con ConvocatoriaCanceladaException.
    [Fact]
    public async Task ConfirmarRanking_ConConvocatoriaCancelada_LanzaConvocatoriaCanceladaYNoPersiste()
    {
        // Arrange (Stub ventana cancelada + Mock UoW)
        var convocatoriaId = UuidV7.Nuevo();
        var r1 = ResultadoConsolidadoMother.Provisional(convocatoriaId: convocatoriaId);
        var (rankingRepo, estadoRepo, convocatoriaClient) = CrearStubsPrecondicionesBase(convocatoriaId, [r1]);
        convocatoriaClient.ObtenerVentanaRevisionAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(new VentanaRevisionConvocatoria(
                convocatoriaId, EstadoConvocatoriaExterna.Cancelada, _inicioRevision, _cierreRevision));
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            rankingRepo: rankingRepo,
            consultaEstadoRepo: estadoRepo,
            convocatoriaClient: convocatoriaClient,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new ConfirmarRankingConvocatoriaCommand(convocatoriaId));

        // Assert
        await accion.Should().ThrowAsync<ConvocatoriaCanceladaException>();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 9.2 (RF-09): Periodo de revisión aún no iniciado bloquea confirmación con PeriodoRevisionNoIniciadoException.
    [Fact]
    public async Task ConfirmarRanking_ConPeriodoRevisionNoIniciado_LanzaPeriodoNoIniciadoYNoPersiste()
    {
        // Arrange (Stub ventana futura + Mock UoW)
        var convocatoriaId = UuidV7.Nuevo();
        var r1 = ResultadoConsolidadoMother.Provisional(convocatoriaId: convocatoriaId);
        var (rankingRepo, estadoRepo, convocatoriaClient) = CrearStubsPrecondicionesBase(convocatoriaId, [r1]);
        convocatoriaClient.ObtenerVentanaRevisionAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(new VentanaRevisionConvocatoria(
                convocatoriaId, EstadoConvocatoriaExterna.Publicada, _ahoraCerrado.AddDays(1), _ahoraCerrado.AddDays(10)));
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            rankingRepo: rankingRepo,
            consultaEstadoRepo: estadoRepo,
            convocatoriaClient: convocatoriaClient,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new ConfirmarRankingConvocatoriaCommand(convocatoriaId));

        // Assert
        await accion.Should().ThrowAsync<PeriodoRevisionNoIniciadoException>();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 9.2 (RF-09): Periodo de revisión aún abierto bloquea confirmación con PeriodoRevisionAbiertoException.
    [Fact]
    public async Task ConfirmarRanking_ConPeriodoRevisionAbierto_LanzaPeriodoAbiertoYNoPersiste()
    {
        // Arrange (Stub ventana abierta + Mock UoW)
        var convocatoriaId = UuidV7.Nuevo();
        var r1 = ResultadoConsolidadoMother.Provisional(convocatoriaId: convocatoriaId);
        var (rankingRepo, estadoRepo, convocatoriaClient) = CrearStubsPrecondicionesBase(convocatoriaId, [r1]);
        convocatoriaClient.ObtenerVentanaRevisionAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(new VentanaRevisionConvocatoria(
                convocatoriaId, EstadoConvocatoriaExterna.Publicada, _ahoraCerrado.AddDays(-1), _ahoraCerrado.AddDays(5)));
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            rankingRepo: rankingRepo,
            consultaEstadoRepo: estadoRepo,
            convocatoriaClient: convocatoriaClient,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new ConfirmarRankingConvocatoriaCommand(convocatoriaId));

        // Assert
        await accion.Should().ThrowAsync<PeriodoRevisionAbiertoException>();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 9.2 (RF-09 / DEC-08): Indisponibilidad de MS-PRG al consultar ventana falla cerrado (503) sin persistir.
    [Fact]
    public async Task ConfirmarRanking_CuandoMsPrgVentanaNoEstaDisponible_PropagaDependenciaNoDisponibleYNoPersiste()
    {
        // Arrange (Stub con DependenciaNoDisponibleException + Mock UoW)
        var convocatoriaId = UuidV7.Nuevo();
        var r1 = ResultadoConsolidadoMother.Provisional(convocatoriaId: convocatoriaId);
        var (rankingRepo, estadoRepo, convocatoriaClient) = CrearStubsPrecondicionesBase(convocatoriaId, [r1]);
        convocatoriaClient.ObtenerVentanaRevisionAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .ThrowsAsync(new DependenciaNoDisponibleException());
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            rankingRepo: rankingRepo,
            consultaEstadoRepo: estadoRepo,
            convocatoriaClient: convocatoriaClient,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new ConfirmarRankingConvocatoriaCommand(convocatoriaId));

        // Assert
        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 9.2 (RF-09 / DEC-08): Disponibilidad nula lanza ConvocatoriaNoEncontradaException sin persistir.
    [Fact]
    public async Task ConfirmarRanking_CuandoDisponibilidadEsNula_LanzaConvocatoriaNoEncontradaYNoPersiste()
    {
        // Arrange (Stub disponibilidad nula + Mock UoW)
        var convocatoriaId = UuidV7.Nuevo();
        var r1 = ResultadoConsolidadoMother.Provisional(convocatoriaId: convocatoriaId);
        var (rankingRepo, estadoRepo, convocatoriaClient) = CrearStubsPrecondicionesBase(convocatoriaId, [r1]);
        var disponibilidadClient = Substitute.For<IDisponibilidadRankingClient>();
        disponibilidadClient.ObtenerDisponibilidadPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns((DisponibilidadProgramaRanking?)null);
        var uow = Substitute.For<IUnitOfWork>();

        var sut = CrearSut(
            rankingRepo: rankingRepo,
            consultaEstadoRepo: estadoRepo,
            convocatoriaClient: convocatoriaClient,
            disponibilidadClient: disponibilidadClient,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new ConfirmarRankingConvocatoriaCommand(convocatoriaId));

        // Assert
        await accion.Should().ThrowAsync<ConvocatoriaNoEncontradaException>();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 9.2 (RF-09 / DEC-08): Programa no encontrado en disponibilidad falla cerrado sin persistir.
    [Fact]
    public async Task ConfirmarRanking_CuandoProgramaBecaNoExiste_PropagaProgramaBecaNoEncontradoYNoPersiste()
    {
        // Arrange (Stub programa no encontrado + Mock UoW)
        var convocatoriaId = UuidV7.Nuevo();
        var r1 = ResultadoConsolidadoMother.Provisional(convocatoriaId: convocatoriaId);
        var (rankingRepo, estadoRepo, convocatoriaClient) = CrearStubsPrecondicionesBase(convocatoriaId, [r1]);
        var disponibilidadClient = Substitute.For<IDisponibilidadRankingClient>();
        disponibilidadClient.ObtenerDisponibilidadPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .ThrowsAsync(new ProgramaBecaNoEncontradoException());
        var uow = Substitute.For<IUnitOfWork>();

        var sut = CrearSut(
            rankingRepo: rankingRepo,
            consultaEstadoRepo: estadoRepo,
            convocatoriaClient: convocatoriaClient,
            disponibilidadClient: disponibilidadClient,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new ConfirmarRankingConvocatoriaCommand(convocatoriaId));

        // Assert
        await accion.Should().ThrowAsync<ProgramaBecaNoEncontradoException>();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 9.2 (RF-09 / DEC-08): Fallo en proveedor de montos estimados falla cerrado (503) sin persistir.
    [Fact]
    public async Task ConfirmarRanking_CuandoProveedorMontoNoEstaDisponible_PropagaDependenciaNoDisponibleYNoPersiste()
    {
        // Arrange (Stub disponibilidad válida + Stub montos falla 503 + Mock UoW)
        var convocatoriaId = UuidV7.Nuevo();
        var programaBecaId = UuidV7.Nuevo();
        var r1 = ResultadoConsolidadoMother.Provisional(convocatoriaId: convocatoriaId);
        var (rankingRepo, estadoRepo, convocatoriaClient) = CrearStubsPrecondicionesBase(convocatoriaId, [r1]);

        var disponibilidadClient = Substitute.For<IDisponibilidadRankingClient>();
        disponibilidadClient.ObtenerDisponibilidadPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(ResultadoConsolidadoMother.Disponibilidad(convocatoriaId, programaBecaId, 2, 2, 5000.00m));

        var proveedorMonto = Substitute.For<IProveedorMontoEstimadoBeca>();
        proveedorMonto.ObtenerMontosEstimadosPorPostulacionAsync(
                convocatoriaId, programaBecaId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new DependenciaNoDisponibleException());
        var uow = Substitute.For<IUnitOfWork>();

        var sut = CrearSut(
            rankingRepo: rankingRepo,
            consultaEstadoRepo: estadoRepo,
            convocatoriaClient: convocatoriaClient,
            disponibilidadClient: disponibilidadClient,
            proveedorMonto: proveedorMonto,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new ConfirmarRankingConvocatoriaCommand(convocatoriaId));

        // Assert
        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 9.2 (RF-09 / RN-POS-07): Empate sin resolver en la línea de corte bloquea confirmación con EmpatesSinResolverEnCorteException (422).
    [Fact]
    public async Task ConfirmarRanking_ConEmpateEnLineaDeCorte_LanzaEmpatesSinResolverYNoPersiste()
    {
        // Arrange (Stubs con empate en cupo 2 + Mocks sin escritura)
        var convocatoriaId = UuidV7.Nuevo();
        var programaBecaId = UuidV7.Nuevo();
        var r1 = ResultadoConsolidadoMother.Provisional(convocatoriaId: convocatoriaId, puntajeConsolidado: 95.00m);
        var r2 = ResultadoConsolidadoMother.Provisional(convocatoriaId: convocatoriaId, puntajeConsolidado: 88.00m);
        var r3 = ResultadoConsolidadoMother.Provisional(convocatoriaId: convocatoriaId, puntajeConsolidado: 88.00m);
        var (rankingRepo, estadoRepo, convocatoriaClient) = CrearStubsPrecondicionesBase(convocatoriaId, [r1, r2, r3]);

        var disponibilidadClient = Substitute.For<IDisponibilidadRankingClient>();
        disponibilidadClient.ObtenerDisponibilidadPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(ResultadoConsolidadoMother.Disponibilidad(convocatoriaId, programaBecaId, 2, 2, 10000.00m));

        var proveedorMonto = Substitute.For<IProveedorMontoEstimadoBeca>();
        proveedorMonto.ObtenerMontosEstimadosPorPostulacionAsync(
                convocatoriaId, programaBecaId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, decimal>
            {
                [r1.PostulacionId] = 1000.00m,
                [r2.PostulacionId] = 1000.00m,
                [r3.PostulacionId] = 1000.00m
            });
        var generador = Substitute.For<IGeneradorListaEsperaRanking>();
        var uow = Substitute.For<IUnitOfWork>();

        var sut = CrearSut(
            rankingRepo: rankingRepo,
            consultaEstadoRepo: estadoRepo,
            convocatoriaClient: convocatoriaClient,
            disponibilidadClient: disponibilidadClient,
            proveedorMonto: proveedorMonto,
            generadorListaEspera: generador,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new ConfirmarRankingConvocatoriaCommand(convocatoriaId));

        // Assert
        await accion.Should()
            .ThrowAsync<EmpatesSinResolverEnCorteException>()
            .Where(ex => ex.Codigo == "EMPATES_SIN_RESOLVER" && ex.EstadoHttp == 422);
        r1.EstadoConfirmacionRanking.Should().Be(EstadoRanking.Provisional);
        r2.EstadoConfirmacionRanking.Should().Be(EstadoRanking.Provisional);
        r3.EstadoConfirmacionRanking.Should().Be(EstadoRanking.Provisional);
        await generador.DidNotReceiveWithAnyArgs()
            .GenerarDesdeRankingConfirmadoAsync(default, default, default!, default, default, default);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 9.2 (RF-09): Discrepancia sin revisar en el corte sin acuse explícito rechaza con DiscrepanciasSinRevisarEnCorteException (422).
    [Fact]
    public async Task ConfirmarRanking_ConDiscrepanciaEnCorteSinAcuse_LanzaDiscrepanciasSinRevisarYNoPersiste()
    {
        // Arrange (Stub con alerta sin revisar en posición 1 + Mock UoW)
        var convocatoriaId = UuidV7.Nuevo();
        var programaBecaId = UuidV7.Nuevo();
        var r1 = ResultadoConsolidadoMother.ProvisionalConDiscrepancia(convocatoriaId: convocatoriaId, puntajeConsolidado: 95.00m);
        var r2 = ResultadoConsolidadoMother.Provisional(convocatoriaId: convocatoriaId, puntajeConsolidado: 85.00m);
        var (rankingRepo, estadoRepo, convocatoriaClient) = CrearStubsPrecondicionesBase(convocatoriaId, [r1, r2]);

        var disponibilidadClient = Substitute.For<IDisponibilidadRankingClient>();
        disponibilidadClient.ObtenerDisponibilidadPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(ResultadoConsolidadoMother.Disponibilidad(convocatoriaId, programaBecaId, 1, 1, 10000.00m));

        var proveedorMonto = Substitute.For<IProveedorMontoEstimadoBeca>();
        proveedorMonto.ObtenerMontosEstimadosPorPostulacionAsync(
                convocatoriaId, programaBecaId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, decimal>
            {
                [r1.PostulacionId] = 1500.00m,
                [r2.PostulacionId] = 1500.00m
            });
        var uow = Substitute.For<IUnitOfWork>();

        var sut = CrearSut(
            rankingRepo: rankingRepo,
            consultaEstadoRepo: estadoRepo,
            convocatoriaClient: convocatoriaClient,
            disponibilidadClient: disponibilidadClient,
            proveedorMonto: proveedorMonto,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new ConfirmarRankingConvocatoriaCommand(convocatoriaId, ConfirmarConAdvertenciaDiscrepancias: false));

        // Assert
        await accion.Should()
            .ThrowAsync<DiscrepanciasSinRevisarEnCorteException>()
            .Where(ex => ex.Codigo == "DISCREPANCIAS_SIN_REVISAR_EN_CORTE" && ex.EstadoHttp == 422);
        r1.EstadoConfirmacionRanking.Should().Be(EstadoRanking.Provisional);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 9.2 (RF-09): Con acuse explícito de advertencia de discrepancias permite confirmar y guardar.
    [Fact]
    public async Task ConfirmarRanking_ConDiscrepanciaEnCorteYAcuseExplicito_ConfirmaYPersiste()
    {
        // Arrange (Stub con alerta sin revisar + Mocks de escritura)
        var convocatoriaId = UuidV7.Nuevo();
        var programaBecaId = UuidV7.Nuevo();
        var r1 = ResultadoConsolidadoMother.ProvisionalConDiscrepancia(convocatoriaId: convocatoriaId, puntajeConsolidado: 95.00m);
        var r2 = ResultadoConsolidadoMother.Provisional(convocatoriaId: convocatoriaId, puntajeConsolidado: 85.00m);
        var (rankingRepo, estadoRepo, convocatoriaClient) = CrearStubsPrecondicionesBase(convocatoriaId, [r1, r2]);

        var disponibilidadClient = Substitute.For<IDisponibilidadRankingClient>();
        disponibilidadClient.ObtenerDisponibilidadPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(ResultadoConsolidadoMother.Disponibilidad(convocatoriaId, programaBecaId, 1, 1, 10000.00m));

        var proveedorMonto = Substitute.For<IProveedorMontoEstimadoBeca>();
        proveedorMonto.ObtenerMontosEstimadosPorPostulacionAsync(
                convocatoriaId, programaBecaId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, decimal>
            {
                [r1.PostulacionId] = 1500.00m,
                [r2.PostulacionId] = 1500.00m
            });
        var uow = Substitute.For<IUnitOfWork>();

        var sut = CrearSut(
            rankingRepo: rankingRepo,
            consultaEstadoRepo: estadoRepo,
            convocatoriaClient: convocatoriaClient,
            disponibilidadClient: disponibilidadClient,
            proveedorMonto: proveedorMonto,
            uow: uow);

        // Act
        var dto = await sut.HandleAsync(
            new ConfirmarRankingConvocatoriaCommand(convocatoriaId, ConfirmarConAdvertenciaDiscrepancias: true));

        // Assert
        dto.EstadoRanking.Should().Be("CONFIRMADO");
        dto.TieneAdvertenciaDiscrepanciasEnCorte.Should().BeTrue();
        r1.EstadoConfirmacionRanking.Should().Be(EstadoRanking.Confirmado);
        r2.EstadoConfirmacionRanking.Should().Be(EstadoRanking.Confirmado);
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // HU 9.2 (RF-09 / RN-POS-06): Confirmación exitosa fija posiciones, clasificaciones, genera lista de espera y guarda atómicamente con un único commit.
    [Fact]
    public async Task ConfirmarRanking_CuandoPrecondicionesSeCumplen_ConfirmaAtomicamenteYGeneraListaEspera()
    {
        // Arrange (Stubs completos + Mocks de salida)
        using var cts = new CancellationTokenSource();
        var convocatoriaId = UuidV7.Nuevo();
        var programaBecaId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var r1 = ResultadoConsolidadoMother.Provisional(convocatoriaId: convocatoriaId, puntajeConsolidado: 95.00m);
        var r2 = ResultadoConsolidadoMother.Provisional(convocatoriaId: convocatoriaId, puntajeConsolidado: 84.00m);
        var r3 = ResultadoConsolidadoMother.Provisional(convocatoriaId: convocatoriaId, puntajeConsolidado: 72.00m);

        var (rankingRepo, estadoRepo, convocatoriaClient) = CrearStubsPrecondicionesBase(convocatoriaId, [r3, r1, r2]);
        var disponibilidadClient = Substitute.For<IDisponibilidadRankingClient>();
        disponibilidadClient.ObtenerDisponibilidadPorConvocatoriaAsync(convocatoriaId, cts.Token)
            .Returns(ResultadoConsolidadoMother.Disponibilidad(convocatoriaId, programaBecaId, 2, 2, 10000.00m));

        var proveedorMonto = Substitute.For<IProveedorMontoEstimadoBeca>();
        proveedorMonto.ObtenerMontosEstimadosPorPostulacionAsync(
                convocatoriaId,
                programaBecaId,
                Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 3),
                cts.Token)
            .Returns(new Dictionary<Guid, decimal>
            {
                [r1.PostulacionId] = 1800.00m,
                [r2.PostulacionId] = 1600.00m,
                [r3.PostulacionId] = 1200.00m
            });

        var generadorListaEspera = Substitute.For<IGeneradorListaEsperaRanking>();
        var uow = Substitute.For<IUnitOfWork>();

        var sut = CrearSut(
            usuario: ResultadoConsolidadoMother.UsuarioAutenticado(coordinadorId),
            rankingRepo: rankingRepo,
            consultaEstadoRepo: estadoRepo,
            convocatoriaClient: convocatoriaClient,
            disponibilidadClient: disponibilidadClient,
            proveedorMonto: proveedorMonto,
            generadorListaEspera: generadorListaEspera,
            uow: uow);

        // Act
        var dto = await sut.HandleAsync(new ConfirmarRankingConvocatoriaCommand(convocatoriaId), cts.Token);

        // Assert
        dto.ConvocatoriaId.Should().Be(convocatoriaId);
        dto.EstadoRanking.Should().Be("CONFIRMADO");
        dto.FechaConfirmacionRanking.Should().Be(_ahoraCerrado);
        dto.ConfirmadoPorUsuarioId.Should().Be(coordinadorId);
        dto.Disponibilidad.Should().NotBeNull();
        dto.TotalPostulantes.Should().Be(3);
        dto.TotalDentroDeCupo.Should().Be(2);
        dto.TotalListaDeEspera.Should().Be(1);
        dto.MontoTotalDentroDeCupo.Should().Be(3400.00m);
        dto.Elementos.Items.Should().HaveCount(3);

        r1.EstadoConfirmacionRanking.Should().Be(EstadoRanking.Confirmado);
        r1.PosicionRanking.Should().Be(1);
        r1.MontoEstimadoBeca.Should().Be(1800.00m);
        r1.Clasificacion.Should().Be(ClasificacionRanking.DentroDeCupo);
        r1.EsAdjudicable.Should().BeTrue();
        r1.ConfirmadoPorUsuarioId.Should().Be(coordinadorId);
        r1.FechaConfirmacionRanking.Should().Be(_ahoraCerrado);

        r2.PosicionRanking.Should().Be(2);
        r2.Clasificacion.Should().Be(ClasificacionRanking.DentroDeCupo);
        r2.EsAdjudicable.Should().BeTrue();

        r3.PosicionRanking.Should().Be(3);
        r3.Clasificacion.Should().Be(ClasificacionRanking.ListaDeEspera);
        r3.EsAdjudicable.Should().BeFalse();

        await generadorListaEspera.Received(1).GenerarDesdeRankingConfirmadoAsync(
            convocatoriaId,
            programaBecaId,
            Arg.Is<IReadOnlyList<ResultadoConsolidadoRanking>>(lista => lista.Count == 3),
            _ahoraCerrado,
            coordinadorId,
            cts.Token);
        await uow.Received(1).GuardarCambiosAsync(cts.Token);
    }
}
