using Ascenso.Postulaciones.Application.Consolidacion.Comandos.ResolverCasoLimiteRanking;
using Ascenso.Postulaciones.Application.Interfaces;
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

namespace Ascenso.Postulaciones.Application.Tests.RF10_CasosLimiteYListaEspera;

// RF-10 (HU 10.1): Caso de uso ResolverCasoLimiteRankingCommandHandler — autorización, delegación DIRECCION, conflictos y persistencia.
public sealed class ResolverCasoLimiteRankingCommandHandlerTests
{
    private static readonly DateTimeOffset _inicioRevision = new(2026, 11, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _cierreRevision = new(2026, 11, 20, 23, 59, 59, TimeSpan.Zero);
    private static readonly DateTimeOffset _ahoraCerrado = new(2026, 11, 26, 14, 0, 0, TimeSpan.Zero);
    private const string JustificacionValida = "Priorización por mayor vulnerabilidad socioeconómica acreditada en comité.";

    private static ResolverCasoLimiteRankingCommandHandler CrearSut(
        IUsuarioActual? usuario = null,
        IPermisosUsuarioActual? permisos = null,
        IConsultaJefaturaComiteRepository? consultaJefatura = null,
        IVerificadorConflictoInteresDecisor? verificadorConflicto = null,
        IRankingConvocatoriaRepository? rankingRepo = null,
        IConsultaEstadoEvaluacionesConvocatoriaRepository? estadoEvaluacionesRepo = null,
        IConvocatoriaEvaluacionClient? convocatoriaClient = null,
        IDisponibilidadRankingClient? disponibilidadClient = null,
        IProveedorMontoEstimadoBeca? proveedorMonto = null,
        IUnitOfWork? uow = null)
        => new(
            usuario ?? ResultadoConsolidadoMother.UsuarioAutenticado(),
            permisos ?? CrearPermisos(ResolverCasoLimiteRankingCommandHandler.PermisoEvaluacionesConsolidar),
            consultaJefatura ?? Substitute.For<IConsultaJefaturaComiteRepository>(),
            verificadorConflicto ?? CrearVerificadorSinConflicto(),
            rankingRepo ?? Substitute.For<IRankingConvocatoriaRepository>(),
            estadoEvaluacionesRepo ?? Substitute.For<IConsultaEstadoEvaluacionesConvocatoriaRepository>(),
            convocatoriaClient ?? Substitute.For<IConvocatoriaEvaluacionClient>(),
            disponibilidadClient ?? Substitute.For<IDisponibilidadRankingClient>(),
            proveedorMonto ?? Substitute.For<IProveedorMontoEstimadoBeca>(),
            uow ?? Substitute.For<IUnitOfWork>(),
            new ResolverCasoLimiteRankingCommandValidator(),
            new FakeTimeProvider(_ahoraCerrado));

    // HU 10.1 (RF-10): Comando inválido falla en validación sin persistir.
    [Fact]
    public async Task ResolverCasoLimite_ConComandoInvalido_LanzaValidationExceptionYNoPersiste()
    {
        // Arrange (Mock de salida)
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(uow: uow);
        var comando = new ResolverCasoLimiteRankingCommand(Guid.Empty, [], "corta");

        // Act
        var accion = () => sut.HandleAsync(comando, CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<ValidationException>();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 10.1 (RF-10): Usuario no autenticado lanza NoAutenticadoException sin persistir.
    [Fact]
    public async Task ResolverCasoLimite_SinUsuarioAutenticado_LanzaNoAutenticadoYNoPersiste()
    {
        // Arrange (Stub de usuario + Mock de salida)
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(usuario: ResultadoConsolidadoMother.UsuarioNoAutenticado(), uow: uow);
        var comando = new ResolverCasoLimiteRankingCommand(UuidV7.Nuevo(), [UuidV7.Nuevo()], JustificacionValida);

        // Act
        var accion = () => sut.HandleAsync(comando, CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<NoAutenticadoException>();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 10.1 (RF-10 / HU 37.1): Usuario sin permiso evaluaciones:consolidar ni jefatura activa recibe 403 PERMISO_DENEGADO sin persistir.
    [Fact]
    public async Task ResolverCasoLimite_SinPermisoConsolidarNiJefaturaActiva_LanzaPermisoDenegadoYNoPersiste()
    {
        // Arrange (Stubs de autorización PBAC + Mock de salida)
        var convocatoriaId = UuidV7.Nuevo();
        var miembroId = UuidV7.Nuevo();
        var consultaJefatura = Substitute.For<IConsultaJefaturaComiteRepository>();
        consultaJefatura.EsJefaturaActivaEnConvocatoriaAsync(convocatoriaId, miembroId, Arg.Any<CancellationToken>())
            .Returns(false);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            usuario: ResultadoConsolidadoMother.UsuarioAutenticado(miembroId),
            permisos: CrearPermisos("evaluaciones:calificar"),
            consultaJefatura: consultaJefatura,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new ResolverCasoLimiteRankingCommand(convocatoriaId, [UuidV7.Nuevo()], JustificacionValida),
            CancellationToken.None);

        // Assert
        var ex = (await accion.Should().ThrowAsync<PermisoDenegadoResolucionCasoLimiteException>()).Which;
        ex.Codigo.Should().Be("PERMISO_DENEGADO");
        ex.EstadoHttp.Should().Be(403);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 10.1 (RF-10 / RN-POS-06 / HU 37.1): Usuario con permiso evaluaciones:consolidar resuelve caso límite directo sin consultar jefatura y persiste.
    [Fact]
    public async Task ResolverCasoLimite_ConPermisoEvaluacionesConsolidarSinConflicto_ResuelveYPersisteSinConsultarJefatura()
    {
        // Arrange (Stubs de entrada + Dummy de jefatura + Mock de salida)
        var convocatoriaId = UuidV7.Nuevo();
        var decisorId = UuidV7.Nuevo();
        var (r1, r2, r3, montos, disponibilidad) = CrearEscenarioEmpatePorCupo(convocatoriaId);
        var (rankingRepo, estadoRepo, convClient, dispClient, montoProv) =
            ConfigurarPrecondiciones(convocatoriaId, [r1, r2, r3], disponibilidad, montos);
        var consultaJefatura = Substitute.For<IConsultaJefaturaComiteRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            usuario: ResultadoConsolidadoMother.UsuarioAutenticado(decisorId),
            permisos: CrearPermisos(ResolverCasoLimiteRankingCommandHandler.PermisoEvaluacionesConsolidar),
            consultaJefatura: consultaJefatura,
            rankingRepo: rankingRepo,
            estadoEvaluacionesRepo: estadoRepo,
            convocatoriaClient: convClient,
            disponibilidadClient: dispClient,
            proveedorMonto: montoProv,
            uow: uow);

        // Act
        var dto = await sut.HandleAsync(
            new ResolverCasoLimiteRankingCommand(convocatoriaId, [r3.PostulacionId], JustificacionValida),
            CancellationToken.None);

        // Assert
        dto.TieneEmpateEnLineaDeCorte.Should().BeFalse();
        dto.TieneCasoLimiteResuelto.Should().BeTrue();
        r3.DecididoPorUsuarioId.Should().Be(decisorId);
        r3.SeleccionadoEnCasoLimite.Should().BeTrue();
        consultaJefatura.ReceivedCalls().Should().BeEmpty();
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // HU 10.1 (RF-10 / RN-POS-06 / HU 37.1): Decisor con evaluaciones:consolidar y conflicto de interés sobre el grupo afectado recibe 403 sin persistir.
    [Fact]
    public async Task ResolverCasoLimite_ConPermisoConsolidarYConflictoInteres_Lanza403YNoPersiste()
    {
        // Arrange (Stubs de entrada + conflicto activo + Mock de salida)
        var convocatoriaId = UuidV7.Nuevo();
        var direccionId = UuidV7.Nuevo();
        var (r1, r2, r3, montos, disponibilidad) = CrearEscenarioEmpatePorCupo(convocatoriaId);
        var (rankingRepo, estadoRepo, convClient, dispClient, montoProv) =
            ConfigurarPrecondiciones(convocatoriaId, [r1, r2, r3], disponibilidad, montos);
        var verificador = Substitute.For<IVerificadorConflictoInteresDecisor>();
        verificador.TieneConflictoEnPostulacionesAsync(
                convocatoriaId,
                direccionId,
                Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.SequenceEqual(new[] { r2.PostulacionId, r3.PostulacionId })),
                Arg.Any<CancellationToken>())
            .Returns(true);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            usuario: ResultadoConsolidadoMother.UsuarioAutenticado(direccionId),
            permisos: CrearPermisos(ResolverCasoLimiteRankingCommandHandler.PermisoEvaluacionesConsolidar),
            verificadorConflicto: verificador,
            rankingRepo: rankingRepo,
            estadoEvaluacionesRepo: estadoRepo,
            convocatoriaClient: convClient,
            disponibilidadClient: dispClient,
            proveedorMonto: montoProv,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new ResolverCasoLimiteRankingCommand(convocatoriaId, [r3.PostulacionId], JustificacionValida),
            CancellationToken.None);

        // Assert
        var ex = (await accion.Should().ThrowAsync<ConflictoInteresDecisorCasoLimiteException>()).Which;
        ex.Codigo.Should().Be("CONFLICTO_INTERES_DECISOR");
        ex.EstadoHttp.Should().Be(403);
        r2.TieneDecisionCasoLimite.Should().BeFalse();
        r3.TieneDecisionCasoLimite.Should().BeFalse();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 10.1 (RF-10 / RN-POS-06): Coordinador con conflicto de interés sobre el grupo afectado recibe 403 sin persistir.
    [Fact]
    public async Task ResolverCasoLimite_PorCoordinadorConConflictoInteres_Lanza403YNoPersiste()
    {
        // Arrange (Stubs de entrada + conflicto activo + Mock de salida)
        var convocatoriaId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var (r1, r2, r3, montos, disponibilidad) = CrearEscenarioEmpatePorCupo(convocatoriaId);
        var (rankingRepo, estadoRepo, convClient, dispClient, montoProv) =
            ConfigurarPrecondiciones(convocatoriaId, [r1, r2, r3], disponibilidad, montos);
        var verificador = Substitute.For<IVerificadorConflictoInteresDecisor>();
        verificador.TieneConflictoEnPostulacionesAsync(
                convocatoriaId,
                coordinadorId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>())
            .Returns(true);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            usuario: ResultadoConsolidadoMother.UsuarioAutenticado(coordinadorId),
            verificadorConflicto: verificador,
            rankingRepo: rankingRepo,
            estadoEvaluacionesRepo: estadoRepo,
            convocatoriaClient: convClient,
            disponibilidadClient: dispClient,
            proveedorMonto: montoProv,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new ResolverCasoLimiteRankingCommand(convocatoriaId, [r3.PostulacionId], JustificacionValida),
            CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<ConflictoInteresDecisorCasoLimiteException>();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 10.1 (RF-10): Convocatoria sin resultados consolidados lanza 422 RANKING_SIN_RESULTADOS sin persistir.
    [Fact]
    public async Task ResolverCasoLimite_SinResultadosConsolidados_LanzaRankingSinResultadosYNoPersiste()
    {
        // Arrange (Stub vacío + Mock de salida)
        var convocatoriaId = UuidV7.Nuevo();
        var rankingRepo = Substitute.For<IRankingConvocatoriaRepository>();
        rankingRepo.ListarParaConfirmarPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns([]);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(rankingRepo: rankingRepo, uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new ResolverCasoLimiteRankingCommand(convocatoriaId, [UuidV7.Nuevo()], JustificacionValida),
            CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<RankingSinResultadosConsolidadosException>();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 10.1 (RF-10): Ranking ya confirmado lanza 409 RANKING_YA_CONFIRMADO sin persistir.
    [Fact]
    public async Task ResolverCasoLimite_CuandoRankingYaEstaConfirmado_LanzaRankingYaConfirmadoYNoPersiste()
    {
        // Arrange (Stub confirmado + Mock de salida)
        var convocatoriaId = UuidV7.Nuevo();
        var confirmado = ResultadoConsolidadoMother.Confirmado(convocatoriaId);
        var rankingRepo = Substitute.For<IRankingConvocatoriaRepository>();
        rankingRepo.ListarParaConfirmarPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns([confirmado]);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(rankingRepo: rankingRepo, uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new ResolverCasoLimiteRankingCommand(convocatoriaId, [confirmado.PostulacionId], JustificacionValida),
            CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<RankingYaConfirmadoException>();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 10.1 (RF-10): Evaluaciones pendientes o sin consolidar lanza 409 EVALUACIONES_PENDIENTES sin persistir.
    [Fact]
    public async Task ResolverCasoLimite_ConEvaluacionesPendientes_LanzaEvaluacionesPendientesYNoPersiste()
    {
        // Arrange (Stub con pendientes + Mock de salida)
        var convocatoriaId = UuidV7.Nuevo();
        var provisional = ResultadoConsolidadoMother.Provisional(convocatoriaId);
        var rankingRepo = Substitute.For<IRankingConvocatoriaRepository>();
        rankingRepo.ListarParaConfirmarPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns([provisional]);
        var estadoRepo = Substitute.For<IConsultaEstadoEvaluacionesConvocatoriaRepository>();
        estadoRepo.ExistenEvaluacionesPendientesOSinConsolidarAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(true);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(rankingRepo: rankingRepo, estadoEvaluacionesRepo: estadoRepo, uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new ResolverCasoLimiteRankingCommand(convocatoriaId, [provisional.PostulacionId], JustificacionValida),
            CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<EvaluacionesPendientesParaConsolidarException>();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 10.1 (RF-10): Ventana de revisión nula, cancelada, no iniciada, abierta o MS-PRG caído falla cerrado sin persistir.
    [Fact]
    public async Task ResolverCasoLimite_CuandoConvocatoriaNoExisteEnMsPrg_LanzaConvocatoriaNoEncontradaYNoPersiste()
    {
        // Arrange (Stub ventana nula + Mock de salida)
        var convocatoriaId = UuidV7.Nuevo();
        var provisional = ResultadoConsolidadoMother.Provisional(convocatoriaId);
        var (rankingRepo, estadoRepo, convClient, _, _) = ConfigurarHastaVentana(convocatoriaId, provisional, null);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(rankingRepo: rankingRepo, estadoEvaluacionesRepo: estadoRepo, convocatoriaClient: convClient, uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new ResolverCasoLimiteRankingCommand(convocatoriaId, [provisional.PostulacionId], JustificacionValida),
            CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<ConvocatoriaNoEncontradaException>();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 10.1 (RF-10): Convocatoria cancelada en MS-PRG lanza ConvocatoriaCanceladaException sin persistir.
    [Fact]
    public async Task ResolverCasoLimite_CuandoConvocatoriaEstaCancelada_LanzaConvocatoriaCanceladaYNoPersiste()
    {
        // Arrange (Stub ventana cancelada + Mock de salida)
        var convocatoriaId = UuidV7.Nuevo();
        var provisional = ResultadoConsolidadoMother.Provisional(convocatoriaId);
        var ventana = new VentanaRevisionConvocatoria(convocatoriaId, EstadoConvocatoriaExterna.Cancelada, _inicioRevision, _cierreRevision);
        var (rankingRepo, estadoRepo, convClient, _, _) = ConfigurarHastaVentana(convocatoriaId, provisional, ventana);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(rankingRepo: rankingRepo, estadoEvaluacionesRepo: estadoRepo, convocatoriaClient: convClient, uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new ResolverCasoLimiteRankingCommand(convocatoriaId, [provisional.PostulacionId], JustificacionValida),
            CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<ConvocatoriaCanceladaException>();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 10.1 (RF-10): Periodo de revisión no iniciado lanza PeriodoRevisionNoIniciadoException sin persistir.
    [Fact]
    public async Task ResolverCasoLimite_CuandoPeriodoRevisionNoIniciado_LanzaPeriodoNoIniciadoYNoPersiste()
    {
        // Arrange (Stub ventana futura + Mock de salida)
        var convocatoriaId = UuidV7.Nuevo();
        var provisional = ResultadoConsolidadoMother.Provisional(convocatoriaId);
        var ventana = new VentanaRevisionConvocatoria(
            convocatoriaId,
            EstadoConvocatoriaExterna.Publicada,
            _ahoraCerrado.AddDays(1),
            _ahoraCerrado.AddDays(5));
        var (rankingRepo, estadoRepo, convClient, _, _) = ConfigurarHastaVentana(convocatoriaId, provisional, ventana);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(rankingRepo: rankingRepo, estadoEvaluacionesRepo: estadoRepo, convocatoriaClient: convClient, uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new ResolverCasoLimiteRankingCommand(convocatoriaId, [provisional.PostulacionId], JustificacionValida),
            CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<PeriodoRevisionNoIniciadoException>();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 10.1 (RF-10): Periodo de revisión aún abierto lanza PeriodoRevisionAbiertoException sin persistir.
    [Fact]
    public async Task ResolverCasoLimite_CuandoPeriodoRevisionAbierto_LanzaPeriodoAbiertoYNoPersiste()
    {
        // Arrange (Stub ventana abierta + Mock de salida)
        var convocatoriaId = UuidV7.Nuevo();
        var provisional = ResultadoConsolidadoMother.Provisional(convocatoriaId);
        var ventana = new VentanaRevisionConvocatoria(
            convocatoriaId,
            EstadoConvocatoriaExterna.Publicada,
            _inicioRevision,
            _ahoraCerrado.AddDays(2));
        var (rankingRepo, estadoRepo, convClient, _, _) = ConfigurarHastaVentana(convocatoriaId, provisional, ventana);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(rankingRepo: rankingRepo, estadoEvaluacionesRepo: estadoRepo, convocatoriaClient: convClient, uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new ResolverCasoLimiteRankingCommand(convocatoriaId, [provisional.PostulacionId], JustificacionValida),
            CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<PeriodoRevisionAbiertoException>();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 10.1 (RF-10): Disponibilidad nula o MS-PRG indisponible falla cerrado sin persistir.
    [Fact]
    public async Task ResolverCasoLimite_CuandoDisponibilidadMsPrgFallaCerrado_PropagaExcepcionYNoPersiste()
    {
        // Arrange (Stub fail-closed 503 + Mock de salida)
        var convocatoriaId = UuidV7.Nuevo();
        var provisional = ResultadoConsolidadoMother.Provisional(convocatoriaId);
        var ventana = new VentanaRevisionConvocatoria(convocatoriaId, EstadoConvocatoriaExterna.Cerrada, _inicioRevision, _cierreRevision);
        var (rankingRepo, estadoRepo, convClient, dispClient, _) = ConfigurarHastaVentana(convocatoriaId, provisional, ventana);
        dispClient.ObtenerDisponibilidadPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .ThrowsAsync(new DependenciaNoDisponibleException());
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            rankingRepo: rankingRepo,
            estadoEvaluacionesRepo: estadoRepo,
            convocatoriaClient: convClient,
            disponibilidadClient: dispClient,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new ResolverCasoLimiteRankingCommand(convocatoriaId, [provisional.PostulacionId], JustificacionValida),
            CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 10.1 (RF-10): Sin caso límite activo cuando nadie tiene decisión lanza 422 CASO_LIMITE_NO_DETECTADO sin persistir.
    [Fact]
    public async Task ResolverCasoLimite_SinCasoLimiteActivo_LanzaCasoLimiteNoDetectadoYNoPersiste()
    {
        // Arrange (Stubs sin empate + Mock de salida)
        var convocatoriaId = UuidV7.Nuevo();
        var (r1, r2, r3, montos, _) = CrearEscenarioEmpatePorCupo(convocatoriaId);
        var disponibilidadAmplia = ResultadoConsolidadoMother.Disponibilidad(convocatoriaId, cuposAsignados: 5, cuposPrograma: 5);
        var (rankingRepo, estadoRepo, convClient, dispClient, montoProv) =
            ConfigurarPrecondiciones(convocatoriaId, [r1, r2, r3], disponibilidadAmplia, montos);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            rankingRepo: rankingRepo,
            estadoEvaluacionesRepo: estadoRepo,
            convocatoriaClient: convClient,
            disponibilidadClient: dispClient,
            proveedorMonto: montoProv,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new ResolverCasoLimiteRankingCommand(convocatoriaId, [r2.PostulacionId], JustificacionValida),
            CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<CasoLimiteNoDetectadoException>();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 10.1 (RF-10 / RN-AUD-01): Re-intentar resolver un caso límite ya resuelto lanza 409 CASO_LIMITE_YA_RESUELTO sin persistir.
    [Fact]
    public async Task ResolverCasoLimite_CuandoYaFueResuelto_LanzaCasoLimiteYaResueltoYNoPersiste()
    {
        // Arrange (Stubs con decisión ya registrada + Mock de salida)
        var convocatoriaId = UuidV7.Nuevo();
        var (r1, r2, r3, montos, disponibilidad) = CrearEscenarioEmpatePorCupo(convocatoriaId);
        var (rankingRepo, estadoRepo, convClient, dispClient, montoProv) =
            ConfigurarPrecondiciones(convocatoriaId, [r1, r2, r3], disponibilidad, montos);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            rankingRepo: rankingRepo,
            estadoEvaluacionesRepo: estadoRepo,
            convocatoriaClient: convClient,
            disponibilidadClient: dispClient,
            proveedorMonto: montoProv,
            uow: uow);
        await sut.HandleAsync(
            new ResolverCasoLimiteRankingCommand(convocatoriaId, [r3.PostulacionId], JustificacionValida),
            CancellationToken.None);
        uow.ClearReceivedCalls();

        // Act
        var accion = () => sut.HandleAsync(
            new ResolverCasoLimiteRankingCommand(convocatoriaId, [r2.PostulacionId], JustificacionValida),
            CancellationToken.None);

        // Assert
        var ex = (await accion.Should().ThrowAsync<CasoLimiteYaResueltoException>()).Which;
        ex.EstadoHttp.Should().Be(409);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 10.1 (RF-10): Coordinador resuelve empate por cupo, actualiza ranking provisional y guarda cambios con el token.
    [Fact]
    public async Task ResolverCasoLimite_EmpatePorCupoPorCoordinador_ResuelveYPersiste()
    {
        // Arrange (Stubs de entrada + Mock de salida)
        var convocatoriaId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var (r1, r2, r3, montos, disponibilidad) = CrearEscenarioEmpatePorCupo(convocatoriaId);
        var (rankingRepo, estadoRepo, convClient, dispClient, montoProv) =
            ConfigurarPrecondiciones(convocatoriaId, [r1, r2, r3], disponibilidad, montos);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            usuario: ResultadoConsolidadoMother.UsuarioAutenticado(coordinadorId),
            rankingRepo: rankingRepo,
            estadoEvaluacionesRepo: estadoRepo,
            convocatoriaClient: convClient,
            disponibilidadClient: dispClient,
            proveedorMonto: montoProv,
            uow: uow);
        using var cts = new CancellationTokenSource();

        // Act
        var dto = await sut.HandleAsync(
            new ResolverCasoLimiteRankingCommand(convocatoriaId, [r3.PostulacionId], $"  {JustificacionValida}  "),
            cts.Token);

        // Assert
        dto.EstadoRanking.Should().Be("PROVISIONAL");
        dto.TieneEmpateEnLineaDeCorte.Should().BeFalse();
        dto.TieneCasoLimiteResuelto.Should().BeTrue();
        dto.TotalDentroDeCupo.Should().Be(2);
        dto.TotalListaDeEspera.Should().Be(1);
        dto.Elementos.Items[1].PostulacionId.Should().Be(r3.PostulacionId);
        dto.Elementos.Items[1].Clasificacion.Should().Be("DENTRO_DE_CUPO");
        dto.Elementos.Items[2].PostulacionId.Should().Be(r2.PostulacionId);
        dto.Elementos.Items[2].Clasificacion.Should().Be("LISTA_DE_ESPERA");
        r3.DecididoPorUsuarioId.Should().Be(coordinadorId);
        r3.FechaDecisionCasoLimite.Should().Be(_ahoraCerrado);
        await uow.Received(1).GuardarCambiosAsync(cts.Token);
    }

    // HU 10.1 (RF-10): Jefatura activa del comité resuelve empate por presupuesto y persiste.
    [Fact]
    public async Task ResolverCasoLimite_EmpatePorPresupuestoPorJefaturaActiva_ResuelveYPersiste()
    {
        // Arrange (Stubs de jefatura y empate presupuestario + Mock de salida)
        var convocatoriaId = UuidV7.Nuevo();
        var jefaturaId = UuidV7.Nuevo();
        var r1 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntajeConsolidado: 90.00m, fechaConsolidacion: _cierreRevision.AddHours(-2));
        var r2 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntajeConsolidado: 90.00m, fechaConsolidacion: _cierreRevision.AddHours(-2).AddMinutes(1));
        var montos = new Dictionary<Guid, decimal>
        {
            [r1.PostulacionId] = 2000.00m,
            [r2.PostulacionId] = 2000.00m
        };
        var disponibilidad = ResultadoConsolidadoMother.Disponibilidad(convocatoriaId, cuposAsignados: 5, cuposPrograma: 5, presupuestoBruto: 3000.00m);
        var (rankingRepo, estadoRepo, convClient, dispClient, montoProv) =
            ConfigurarPrecondiciones(convocatoriaId, [r1, r2], disponibilidad, montos);
        var consultaJefatura = Substitute.For<IConsultaJefaturaComiteRepository>();
        consultaJefatura.EsJefaturaActivaEnConvocatoriaAsync(convocatoriaId, jefaturaId, Arg.Any<CancellationToken>())
            .Returns(true);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            usuario: ResultadoConsolidadoMother.UsuarioAutenticado(jefaturaId),
            permisos: CrearPermisos("evaluaciones:calificar"),
            consultaJefatura: consultaJefatura,
            rankingRepo: rankingRepo,
            estadoEvaluacionesRepo: estadoRepo,
            convocatoriaClient: convClient,
            disponibilidadClient: dispClient,
            proveedorMonto: montoProv,
            uow: uow);

        // Act
        var dto = await sut.HandleAsync(
            new ResolverCasoLimiteRankingCommand(convocatoriaId, [r2.PostulacionId], JustificacionValida),
            CancellationToken.None);

        // Assert
        dto.TieneEmpateEnLineaDeCorte.Should().BeFalse();
        dto.TieneCasoLimiteResuelto.Should().BeTrue();
        dto.Elementos.Items[0].PostulacionId.Should().Be(r2.PostulacionId);
        dto.Elementos.Items[0].TipoCasoLimite.Should().Be("EMPATE_POR_PRESUPUESTO");
        dto.Elementos.Items[0].DecididoPorUsuarioId.Should().Be(jefaturaId);
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // HU 10.1 (RF-10): Resolución de caso límite presupuestario sin empate persiste atómicamente preservando orden de mérito.
    [Fact]
    public async Task ResolverCasoLimite_PresupuestarioSinEmpate_ResuelveYPersistePreservandoMerito()
    {
        // Arrange (Stubs de caso límite presupuestario + Mock de salida)
        var convocatoriaId = UuidV7.Nuevo();
        var r1 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntajeConsolidado: 94.00m, fechaConsolidacion: _cierreRevision.AddHours(-2));
        var r2 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntajeConsolidado: 89.00m, fechaConsolidacion: _cierreRevision.AddHours(-2).AddMinutes(1));
        var r3 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntajeConsolidado: 80.00m, fechaConsolidacion: _cierreRevision.AddHours(-2).AddMinutes(2));
        var montos = new Dictionary<Guid, decimal>
        {
            [r1.PostulacionId] = 2000.00m,
            [r2.PostulacionId] = 2000.00m,
            [r3.PostulacionId] = 400.00m
        };
        var disponibilidad = ResultadoConsolidadoMother.Disponibilidad(convocatoriaId, cuposAsignados: 5, cuposPrograma: 5, presupuestoBruto: 2500.00m);
        var (rankingRepo, estadoRepo, convClient, dispClient, montoProv) =
            ConfigurarPrecondiciones(convocatoriaId, [r1, r2, r3], disponibilidad, montos);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            rankingRepo: rankingRepo,
            estadoEvaluacionesRepo: estadoRepo,
            convocatoriaClient: convClient,
            disponibilidadClient: dispClient,
            proveedorMonto: montoProv,
            uow: uow);

        // Act
        var dto = await sut.HandleAsync(
            new ResolverCasoLimiteRankingCommand(convocatoriaId, [r3.PostulacionId], JustificacionValida),
            CancellationToken.None);

        // Assert
        dto.TieneCasoLimiteResuelto.Should().BeTrue();
        dto.TotalDentroDeCupo.Should().Be(2);
        dto.MontoTotalDentroDeCupo.Should().Be(2400.00m);
        dto.Elementos.Items[1].Clasificacion.Should().Be("LISTA_DE_ESPERA");
        dto.Elementos.Items[2].Clasificacion.Should().Be("DENTRO_DE_CUPO");
        dto.Elementos.Items[2].TipoCasoLimite.Should().Be("CASO_LIMITE_PRESUPUESTARIO");
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    private static IPermisosUsuarioActual CrearPermisos(params string[] permisosActivos)
    {
        var permisos = Substitute.For<IPermisosUsuarioActual>();
        permisos.TienePermiso(Arg.Any<string>()).Returns(call => permisosActivos.Contains(call.Arg<string>()));
        return permisos;
    }

    private static IVerificadorConflictoInteresDecisor CrearVerificadorSinConflicto()
    {
        var verificador = Substitute.For<IVerificadorConflictoInteresDecisor>();
        verificador.TieneConflictoEnPostulacionesAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>())
            .Returns(false);
        return verificador;
    }

    private static (
        ResultadoConsolidadoRanking R1,
        ResultadoConsolidadoRanking R2,
        ResultadoConsolidadoRanking R3,
        Dictionary<Guid, decimal> Montos,
        DisponibilidadProgramaRanking Disponibilidad)
        CrearEscenarioEmpatePorCupo(Guid convocatoriaId)
    {
        var r1 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntajeConsolidado: 95.00m, fechaConsolidacion: _cierreRevision.AddHours(-2));
        var r2 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntajeConsolidado: 88.00m, fechaConsolidacion: _cierreRevision.AddHours(-2).AddMinutes(1));
        var r3 = ResultadoConsolidadoMother.Provisional(convocatoriaId, puntajeConsolidado: 88.00m, fechaConsolidacion: _cierreRevision.AddHours(-2).AddMinutes(2));
        var montos = new Dictionary<Guid, decimal>
        {
            [r1.PostulacionId] = 1000.00m,
            [r2.PostulacionId] = 1000.00m,
            [r3.PostulacionId] = 1000.00m
        };
        var disponibilidad = ResultadoConsolidadoMother.Disponibilidad(
            convocatoriaId: convocatoriaId,
            cuposAsignados: 2,
            cuposPrograma: 2,
            presupuestoBruto: 10000.00m);

        return (r1, r2, r3, montos, disponibilidad);
    }

    private static (
        IRankingConvocatoriaRepository RankingRepo,
        IConsultaEstadoEvaluacionesConvocatoriaRepository EstadoRepo,
        IConvocatoriaEvaluacionClient ConvClient,
        IDisponibilidadRankingClient DispClient,
        IProveedorMontoEstimadoBeca MontoProv)
        ConfigurarPrecondiciones(
            Guid convocatoriaId,
            IReadOnlyList<ResultadoConsolidadoRanking> resultados,
            DisponibilidadProgramaRanking disponibilidad,
            IReadOnlyDictionary<Guid, decimal> montos)
    {
        var rankingRepo = Substitute.For<IRankingConvocatoriaRepository>();
        rankingRepo.ListarParaConfirmarPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(resultados);

        var estadoRepo = Substitute.For<IConsultaEstadoEvaluacionesConvocatoriaRepository>();
        estadoRepo.ExistenEvaluacionesPendientesOSinConsolidarAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(false);

        var convClient = Substitute.For<IConvocatoriaEvaluacionClient>();
        convClient.ObtenerVentanaRevisionAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(new VentanaRevisionConvocatoria(convocatoriaId, EstadoConvocatoriaExterna.Cerrada, _inicioRevision, _cierreRevision));

        var dispClient = Substitute.For<IDisponibilidadRankingClient>();
        dispClient.ObtenerDisponibilidadPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(disponibilidad);

        var montoProv = Substitute.For<IProveedorMontoEstimadoBeca>();
        montoProv.ObtenerMontosEstimadosPorPostulacionAsync(
                convocatoriaId,
                disponibilidad.ProgramaBecaId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>())
            .Returns(montos);

        return (rankingRepo, estadoRepo, convClient, dispClient, montoProv);
    }

    private static (
        IRankingConvocatoriaRepository RankingRepo,
        IConsultaEstadoEvaluacionesConvocatoriaRepository EstadoRepo,
        IConvocatoriaEvaluacionClient ConvClient,
        IDisponibilidadRankingClient DispClient,
        IProveedorMontoEstimadoBeca MontoProv)
        ConfigurarHastaVentana(
            Guid convocatoriaId,
            ResultadoConsolidadoRanking provisional,
            VentanaRevisionConvocatoria? ventana)
    {
        var rankingRepo = Substitute.For<IRankingConvocatoriaRepository>();
        rankingRepo.ListarParaConfirmarPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns([provisional]);

        var estadoRepo = Substitute.For<IConsultaEstadoEvaluacionesConvocatoriaRepository>();
        estadoRepo.ExistenEvaluacionesPendientesOSinConsolidarAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(false);

        var convClient = Substitute.For<IConvocatoriaEvaluacionClient>();
        convClient.ObtenerVentanaRevisionAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(ventana);

        return (
            rankingRepo,
            estadoRepo,
            convClient,
            Substitute.For<IDisponibilidadRankingClient>(),
            Substitute.For<IProveedorMontoEstimadoBeca>());
    }
}
