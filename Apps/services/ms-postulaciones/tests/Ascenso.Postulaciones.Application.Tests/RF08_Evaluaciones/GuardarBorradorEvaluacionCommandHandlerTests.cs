using Ascenso.Postulaciones.Application.Evaluaciones.Comandos.GuardarBorradorEvaluacion;
using Ascenso.Postulaciones.Application.Evaluaciones.Interfaces;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Application.Tests.Dobles;
using Ascenso.Postulaciones.Application.Tests.ObjectMothers;
using Ascenso.Postulaciones.Domain.Asignaciones.Agregados;
using Ascenso.Postulaciones.Domain.Comites.Agregados;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Evaluaciones.Agregados;
using Ascenso.Postulaciones.Domain.Evaluaciones.ObjetosValor;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Rubricas.Agregados;
using FluentAssertions;
using FluentValidation;
using NSubstitute;

namespace Ascenso.Postulaciones.Application.Tests.RF08_Evaluaciones;

// RF-08 (HU 8.1): Caso de uso GuardarBorradorEvaluacionCommandHandler — creación/actualización, ventana de revisión y bloqueo atómico en transacción.
public sealed class GuardarBorradorEvaluacionCommandHandlerTests
{
    private static readonly DateTimeOffset _ahora =
        new(2026, 11, 25, 15, 0, 0, TimeSpan.Zero);

    private static GuardarBorradorEvaluacionCommandHandler CrearSut(
        IUsuarioActual? usuario = null,
        IConsultaAsignacionParaEvaluacionRepository? asignacionRepo = null,
        IConvocatoriaEvaluacionClient? convocatoriaClient = null,
        IComiteEvaluadorRepository? comiteRepo = null,
        IConsultaRubricaParaEvaluacionRepository? rubricaRepo = null,
        IEvaluacionRepository? evaluacionRepo = null,
        IBloqueadorRubricaEvaluacion? bloqueadorRubrica = null,
        IUnitOfWork? uow = null,
        DateTimeOffset? ahora = null)
        => new(
            usuario ?? EvaluacionMother.UsuarioAutenticado(),
            asignacionRepo ?? Substitute.For<IConsultaAsignacionParaEvaluacionRepository>(),
            convocatoriaClient ?? Substitute.For<IConvocatoriaEvaluacionClient>(),
            comiteRepo ?? Substitute.For<IComiteEvaluadorRepository>(),
            rubricaRepo ?? Substitute.For<IConsultaRubricaParaEvaluacionRepository>(),
            evaluacionRepo ?? Substitute.For<IEvaluacionRepository>(),
            bloqueadorRubrica ?? Substitute.For<IBloqueadorRubricaEvaluacion>(),
            uow ?? EvaluacionMother.UnitOfWorkTransaccional(),
            new GuardarBorradorEvaluacionCommandValidator(),
            new FakeTimeProvider(ahora ?? _ahora));

    private static (
        IConsultaAsignacionParaEvaluacionRepository AsignacionRepo,
        IConvocatoriaEvaluacionClient ConvocatoriaClient,
        IComiteEvaluadorRepository ComiteRepo,
        IConsultaRubricaParaEvaluacionRepository RubricaRepo,
        IEvaluacionRepository EvaluacionRepo) CrearStubsEscenario(
        ComiteEvaluador comite,
        AsignacionEvaluacion asignacion,
        RubricaEvaluacion rubrica,
        Evaluacion? evaluacionExistente = null,
        VentanaRevisionConvocatoria? ventana = null)
    {
        var asignacionRepo = Substitute.For<IConsultaAsignacionParaEvaluacionRepository>();
        asignacionRepo.ObtenerParaActualizarPorIdAsync(asignacion.Id, Arg.Any<CancellationToken>())
            .Returns(asignacion);

        var convocatoriaClient = EvaluacionMother.ClienteConvocatoriaConVentana(
            ventana ?? EvaluacionMother.VentanaAbierta(asignacion.ConvocatoriaId));

        var comiteRepo = Substitute.For<IComiteEvaluadorRepository>();
        comiteRepo.ObtenerPorIdAsync(comite.Id, Arg.Any<CancellationToken>())
            .Returns(comite);

        var rubricaRepo = Substitute.For<IConsultaRubricaParaEvaluacionRepository>();
        rubricaRepo.ObtenerPorProgramaYConvocatoriaAsync(comite.ProgramaBecaId, comite.ConvocatoriaId, Arg.Any<CancellationToken>())
            .Returns(rubrica);

        var evaluacionRepo = Substitute.For<IEvaluacionRepository>();
        evaluacionRepo.ObtenerParaActualizarPorAsignacionAsync(asignacion.Id, Arg.Any<CancellationToken>())
            .Returns(evaluacionExistente);

        return (asignacionRepo, convocatoriaClient, comiteRepo, rubricaRepo, evaluacionRepo);
    }

    // HU 8.1 (RF-08 / RN-POS-05 / C5): Primer borrador con rúbrica publicada persiste evaluación y bloquea rúbrica dentro de una única transacción.
    [Fact]
    public async Task GuardarBorrador_CuandoEsPrimerBorradorConRubricaPublicada_PersisteYBloqueaEnTransaccionUnica()
    {
        // Arrange (Stubs de lectura + Mocks de escritura para verificar transacción atómica y bloqueo)
        using var cts = new CancellationTokenSource();
        var (comite, asignacion, rubrica, c1, _, evaluadorId) = EvaluacionMother.EscenarioEvaluable(rubricaBloqueada: false);
        var (asignacionRepo, convocatoriaClient, comiteRepo, rubricaRepo, evaluacionRepo) =
            CrearStubsEscenario(comite, asignacion, rubrica);
        var bloqueador = Substitute.For<IBloqueadorRubricaEvaluacion>();
        var uow = EvaluacionMother.UnitOfWorkTransaccional();

        var eventosTransaccion = new List<string>();
        uow.EjecutarEnTransaccionAsync(Arg.Any<Func<CancellationToken, Task>>(), Arg.Any<CancellationToken>())
            .Returns(async callInfo =>
            {
                eventosTransaccion.Add("INICIO_TX");
                await callInfo.Arg<Func<CancellationToken, Task>>()(callInfo.Arg<CancellationToken>());
                eventosTransaccion.Add("COMMIT_TX");
            });
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                eventosTransaccion.Add("GUARDAR_CAMBIOS");
                return 1;
            });
        bloqueador.BloquearPorPrimeraCalificacionAsync(rubrica.Id, Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                eventosTransaccion.Add("BLOQUEAR_RUBRICA");
                return Task.CompletedTask;
            });

        var sut = CrearSut(
            usuario: EvaluacionMother.UsuarioAutenticado(evaluadorId),
            asignacionRepo: asignacionRepo,
            convocatoriaClient: convocatoriaClient,
            comiteRepo: comiteRepo,
            rubricaRepo: rubricaRepo,
            evaluacionRepo: evaluacionRepo,
            bloqueadorRubrica: bloqueador,
            uow: uow);

        // Act
        var resultado = await sut.HandleAsync(
            new GuardarBorradorEvaluacionCommand(
                asignacion.Id,
                [new DatosCalificacionCriterioCommand(c1.Id, 16.50m, "Muy bien")],
                "Avance inicial"),
            cts.Token);

        // Assert
        resultado.EsCreacion.Should().BeTrue();
        resultado.Evaluacion.Estado.Should().Be("BORRADOR");
        resultado.Evaluacion.PuntajeTotalPonderado.Should().BeNull();
        resultado.Evaluacion.FechaEnvio.Should().BeNull();
        resultado.Evaluacion.Calificaciones.Should().ContainSingle();
        asignacion.Estado.Should().Be(EstadoAsignacionEvaluacion.EnProgreso);
        eventosTransaccion.Should().ContainInOrder("INICIO_TX", "GUARDAR_CAMBIOS", "BLOQUEAR_RUBRICA", "COMMIT_TX");
        await evaluacionRepo.Received(1).AgregarAsync(Arg.Any<Evaluacion>(), cts.Token);
        await uow.Received(1).EjecutarEnTransaccionAsync(Arg.Any<Func<CancellationToken, Task>>(), cts.Token);
        await uow.Received(1).GuardarCambiosAsync(cts.Token);
        await bloqueador.Received(1).BloquearPorPrimeraCalificacionAsync(rubrica.Id, cts.Token);
    }

    // HU 8.1 (RF-08 / RN-POS-05): Si la rúbrica ya está bloqueada, guarda el borrador sin invocar bloqueo nuevamente.
    [Fact]
    public async Task GuardarBorrador_CuandoRubricaYaEstaBloqueada_PersisteSinVolverABloquearRubrica()
    {
        // Arrange (Stubs de lectura + Mocks de escritura)
        var (comite, asignacion, rubrica, c1, _, evaluadorId) = EvaluacionMother.EscenarioEvaluable(rubricaBloqueada: true);
        var (asignacionRepo, convocatoriaClient, comiteRepo, rubricaRepo, evaluacionRepo) =
            CrearStubsEscenario(comite, asignacion, rubrica);
        var bloqueador = Substitute.For<IBloqueadorRubricaEvaluacion>();
        var uow = EvaluacionMother.UnitOfWorkTransaccional();

        var sut = CrearSut(
            usuario: EvaluacionMother.UsuarioAutenticado(evaluadorId),
            asignacionRepo: asignacionRepo,
            convocatoriaClient: convocatoriaClient,
            comiteRepo: comiteRepo,
            rubricaRepo: rubricaRepo,
            evaluacionRepo: evaluacionRepo,
            bloqueadorRubrica: bloqueador,
            uow: uow);

        // Act
        var resultado = await sut.HandleAsync(
            new GuardarBorradorEvaluacionCommand(
                asignacion.Id,
                [new DatosCalificacionCriterioCommand(c1.Id, 14.00m, null)]),
            CancellationToken.None);

        // Assert
        resultado.EsCreacion.Should().BeTrue();
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
        await bloqueador.DidNotReceiveWithAnyArgs().BloquearPorPrimeraCalificacionAsync(default, default);
    }

    // HU 8.1 (RF-08): Cuando ya existe un borrador, lo actualiza in-place (EsCreacion = false) sin llamar a AgregarAsync.
    [Fact]
    public async Task GuardarBorrador_CuandoYaExisteBorrador_ActualizaSinAgregarNuevoRegistro()
    {
        // Arrange (Stubs con borrador previo + Mocks de escritura)
        var (comite, asignacion, rubrica, c1, c2, evaluadorId) = EvaluacionMother.EscenarioEvaluable(rubricaBloqueada: true);
        var borradorPrevio = Evaluacion.CrearBorrador(
            asignacion,
            rubrica,
            [new DatosCalificacionCriterio(c1.Id, 10.00m, "Inicial")],
            "Inicial",
            EvaluacionMother.FechaBase.AddDays(3),
            evaluadorId);
        asignacion.IniciarEvaluacion(EvaluacionMother.FechaBase.AddDays(3), evaluadorId);
        var (asignacionRepo, convocatoriaClient, comiteRepo, rubricaRepo, evaluacionRepo) =
            CrearStubsEscenario(comite, asignacion, rubrica, evaluacionExistente: borradorPrevio);
        var uow = EvaluacionMother.UnitOfWorkTransaccional();

        var sut = CrearSut(
            usuario: EvaluacionMother.UsuarioAutenticado(evaluadorId),
            asignacionRepo: asignacionRepo,
            convocatoriaClient: convocatoriaClient,
            comiteRepo: comiteRepo,
            rubricaRepo: rubricaRepo,
            evaluacionRepo: evaluacionRepo,
            uow: uow);

        // Act
        var resultado = await sut.HandleAsync(
            new GuardarBorradorEvaluacionCommand(
                asignacion.Id,
                [
                    new DatosCalificacionCriterioCommand(c1.Id, 18.00m, "Corregido"),
                    new DatosCalificacionCriterioCommand(c2.Id, 9.00m, "Agregado")
                ],
                "Actualizado"),
            CancellationToken.None);

        // Assert
        resultado.EsCreacion.Should().BeFalse();
        resultado.Evaluacion.Version.Should().Be(2);
        resultado.Evaluacion.Calificaciones.Should().HaveCount(2);
        resultado.Evaluacion.ComentariosGenerales.Should().Be("Actualizado");
        await evaluacionRepo.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // HU 8.1 (RF-08): Permite guardar borrador en los límites exactos de inicio y cierre de la ventana de revisión.
    [Theory]
    [InlineData(EstadoConvocatoriaExterna.Publicada, true)]
    [InlineData(EstadoConvocatoriaExterna.Publicada, false)]
    [InlineData(EstadoConvocatoriaExterna.Cerrada, true)]
    [InlineData(EstadoConvocatoriaExterna.Cerrada, false)]
    public async Task GuardarBorrador_EnLimitesExactosDeVentanaRevision_PersisteBorrador(
        EstadoConvocatoriaExterna estadoConvocatoria,
        bool esLimiteInicio)
    {
        // Arrange (Stubs con ventana en límite exacto + Mock de unidad de trabajo)
        var ahoraLimite = esLimiteInicio
            ? EvaluacionMother.InicioVentanaPorDefecto
            : EvaluacionMother.CierreVentanaPorDefecto;
        var (comite, asignacion, rubrica, c1, _, evaluadorId) = EvaluacionMother.EscenarioEvaluable(rubricaBloqueada: true);
        var ventana = EvaluacionMother.VentanaAbierta(asignacion.ConvocatoriaId, estadoConvocatoria);
        var (asignacionRepo, convocatoriaClient, comiteRepo, rubricaRepo, evaluacionRepo) =
            CrearStubsEscenario(comite, asignacion, rubrica, ventana: ventana);
        var uow = EvaluacionMother.UnitOfWorkTransaccional();

        var sut = CrearSut(
            usuario: EvaluacionMother.UsuarioAutenticado(evaluadorId),
            asignacionRepo: asignacionRepo,
            convocatoriaClient: convocatoriaClient,
            comiteRepo: comiteRepo,
            rubricaRepo: rubricaRepo,
            evaluacionRepo: evaluacionRepo,
            uow: uow,
            ahora: ahoraLimite);

        // Act
        var resultado = await sut.HandleAsync(
            new GuardarBorradorEvaluacionCommand(
                asignacion.Id,
                [new DatosCalificacionCriterioCommand(c1.Id, 16.00m, "En límite")]),
            CancellationToken.None);

        // Assert
        resultado.EsCreacion.Should().BeTrue();
        resultado.Evaluacion.Estado.Should().Be("BORRADOR");
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // HU 8.1 (RF-08 / RN-POS-08): Si la asignación pertenece a otro evaluador, rechaza con 403 sin consultar MS-PRG ni persistir.
    [Fact]
    public async Task GuardarBorrador_CuandoAsignacionEsDeOtroEvaluador_LanzaConfidencialSinConsultarMsPrgNiPersistir()
    {
        // Arrange (Stub de asignación + Dummies de cliente MS-PRG y comité + Mocks de no-persistencia)
        var (_, asignacion, _, c1, _, _) = EvaluacionMother.EscenarioEvaluable();
        var asignacionRepo = Substitute.For<IConsultaAsignacionParaEvaluacionRepository>();
        asignacionRepo.ObtenerParaActualizarPorIdAsync(asignacion.Id, Arg.Any<CancellationToken>())
            .Returns(asignacion);
        var convocatoriaDummy = Substitute.For<IConvocatoriaEvaluacionClient>();
        var bloqueador = Substitute.For<IBloqueadorRubricaEvaluacion>();
        var uow = EvaluacionMother.UnitOfWorkTransaccional();

        var sut = CrearSut(
            usuario: EvaluacionMother.UsuarioAutenticado(UuidV7.Nuevo()),
            asignacionRepo: asignacionRepo,
            convocatoriaClient: convocatoriaDummy,
            bloqueadorRubrica: bloqueador,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new GuardarBorradorEvaluacionCommand(
                asignacion.Id,
                [new DatosCalificacionCriterioCommand(c1.Id, 10.00m, null)]),
            CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<EvaluacionConfidencialException>()
            .Where(ex => ex.Codigo == EvaluacionConfidencialException.CodigoError && ex.EstadoHttp == 403);
        convocatoriaDummy.ReceivedCalls().Should().BeEmpty();
        await uow.DidNotReceiveWithAnyArgs().EjecutarEnTransaccionAsync(default!, default);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
        await bloqueador.DidNotReceiveWithAnyArgs().BloquearPorPrimeraCalificacionAsync(default, default);
    }

    // HU 8.1 (RF-08): Ventana cerrada rechaza con PERIODO_REVISION_CERRADO (409) sin persistir ni bloquear rúbrica.
    [Theory]
    [InlineData(EstadoConvocatoriaExterna.Publicada)]
    [InlineData(EstadoConvocatoriaExterna.Cerrada)]
    public async Task GuardarBorrador_CuandoPeriodoRevisionCerro_LanzaPeriodoCerradoYNoPersiste(
        EstadoConvocatoriaExterna estadoConvocatoria)
    {
        // Arrange (Stubs con ventana cerrada + Mocks de no-persistencia)
        var (comite, asignacion, rubrica, c1, _, evaluadorId) = EvaluacionMother.EscenarioEvaluable();
        var ventana = EvaluacionMother.VentanaAbierta(asignacion.ConvocatoriaId, estadoConvocatoria);
        var (asignacionRepo, convocatoriaClient, comiteRepo, rubricaRepo, evaluacionRepo) =
            CrearStubsEscenario(comite, asignacion, rubrica, ventana: ventana);
        var bloqueador = Substitute.For<IBloqueadorRubricaEvaluacion>();
        var uow = EvaluacionMother.UnitOfWorkTransaccional();

        var sut = CrearSut(
            usuario: EvaluacionMother.UsuarioAutenticado(evaluadorId),
            asignacionRepo: asignacionRepo,
            convocatoriaClient: convocatoriaClient,
            comiteRepo: comiteRepo,
            rubricaRepo: rubricaRepo,
            evaluacionRepo: evaluacionRepo,
            bloqueadorRubrica: bloqueador,
            uow: uow,
            ahora: EvaluacionMother.CierreVentanaPorDefecto.AddTicks(1));

        // Act
        var accion = () => sut.HandleAsync(
            new GuardarBorradorEvaluacionCommand(
                asignacion.Id,
                [new DatosCalificacionCriterioCommand(c1.Id, 16.00m, null)]),
            CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<PeriodoRevisionCerradoException>()
            .Where(ex => ex.Codigo == PeriodoRevisionCerradoException.CodigoError && ex.EstadoHttp == 409);
        await evaluacionRepo.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
        await bloqueador.DidNotReceiveWithAnyArgs().BloquearPorPrimeraCalificacionAsync(default, default);
    }

    // HU 8.1 (RF-08): Ventana no iniciada o convocatoria en borrador rechaza con PERIODO_REVISION_NO_INICIADO (409) sin persistir.
    [Theory]
    [InlineData(EstadoConvocatoriaExterna.Borrador, 0)]
    [InlineData(EstadoConvocatoriaExterna.Publicada, -1)]
    [InlineData(EstadoConvocatoriaExterna.Cerrada, -1)]
    public async Task GuardarBorrador_CuandoPeriodoRevisionNoHaIniciado_LanzaPeriodoNoIniciadoYNoPersiste(
        EstadoConvocatoriaExterna estadoConvocatoria,
        int ticksDesdeInicio)
    {
        // Arrange (Stubs con ventana no iniciada + Mocks de no-persistencia)
        var (comite, asignacion, rubrica, c1, _, evaluadorId) = EvaluacionMother.EscenarioEvaluable();
        var ventana = EvaluacionMother.VentanaAbierta(asignacion.ConvocatoriaId, estadoConvocatoria);
        var (asignacionRepo, convocatoriaClient, comiteRepo, rubricaRepo, evaluacionRepo) =
            CrearStubsEscenario(comite, asignacion, rubrica, ventana: ventana);
        var uow = EvaluacionMother.UnitOfWorkTransaccional();

        var sut = CrearSut(
            usuario: EvaluacionMother.UsuarioAutenticado(evaluadorId),
            asignacionRepo: asignacionRepo,
            convocatoriaClient: convocatoriaClient,
            comiteRepo: comiteRepo,
            rubricaRepo: rubricaRepo,
            evaluacionRepo: evaluacionRepo,
            uow: uow,
            ahora: EvaluacionMother.InicioVentanaPorDefecto.AddTicks(ticksDesdeInicio));

        // Act
        var accion = () => sut.HandleAsync(
            new GuardarBorradorEvaluacionCommand(
                asignacion.Id,
                [new DatosCalificacionCriterioCommand(c1.Id, 16.00m, null)]),
            CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<PeriodoRevisionNoIniciadoException>()
            .Where(ex => ex.Codigo == PeriodoRevisionNoIniciadoException.CodigoError && ex.EstadoHttp == 409);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 8.1 (RF-08): Convocatoria cancelada rechaza con CONVOCATORIA_CANCELADA (409) sin persistir.
    [Fact]
    public async Task GuardarBorrador_CuandoConvocatoriaEstaCancelada_LanzaConvocatoriaCanceladaYNoPersiste()
    {
        // Arrange (Stubs con convocatoria cancelada + Mock de no-persistencia)
        var (comite, asignacion, rubrica, c1, _, evaluadorId) = EvaluacionMother.EscenarioEvaluable();
        var ventana = EvaluacionMother.VentanaAbierta(asignacion.ConvocatoriaId, EstadoConvocatoriaExterna.Cancelada);
        var (asignacionRepo, convocatoriaClient, comiteRepo, rubricaRepo, evaluacionRepo) =
            CrearStubsEscenario(comite, asignacion, rubrica, ventana: ventana);
        var uow = EvaluacionMother.UnitOfWorkTransaccional();

        var sut = CrearSut(
            usuario: EvaluacionMother.UsuarioAutenticado(evaluadorId),
            asignacionRepo: asignacionRepo,
            convocatoriaClient: convocatoriaClient,
            comiteRepo: comiteRepo,
            rubricaRepo: rubricaRepo,
            evaluacionRepo: evaluacionRepo,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new GuardarBorradorEvaluacionCommand(
                asignacion.Id,
                [new DatosCalificacionCriterioCommand(c1.Id, 16.00m, null)]),
            CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<ConvocatoriaCanceladaException>()
            .Where(ex => ex.Codigo == ConvocatoriaCanceladaException.CodigoError && ex.EstadoHttp == 409);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 8.1 (RF-08 / DEC-08): Si MS-PRG falla (503 fail-closed) o retorna nulo (404), no persiste ni bloquea rúbrica.
    [Fact]
    public async Task GuardarBorrador_CuandoMsPrgNoResponde_FallaCerradoCon503YNoPersiste()
    {
        // Arrange (Stub fail-closed en MS-PRG + Mocks de no-persistencia)
        var (_, asignacion, _, c1, _, evaluadorId) = EvaluacionMother.EscenarioEvaluable();
        var asignacionRepo = Substitute.For<IConsultaAsignacionParaEvaluacionRepository>();
        asignacionRepo.ObtenerParaActualizarPorIdAsync(asignacion.Id, Arg.Any<CancellationToken>())
            .Returns(asignacion);
        var convocatoriaClient = Substitute.For<IConvocatoriaEvaluacionClient>();
        convocatoriaClient.ObtenerVentanaRevisionAsync(asignacion.ConvocatoriaId, Arg.Any<CancellationToken>())
            .Returns<Task<VentanaRevisionConvocatoria?>>(_ => throw new DependenciaNoDisponibleException());
        var bloqueador = Substitute.For<IBloqueadorRubricaEvaluacion>();
        var uow = EvaluacionMother.UnitOfWorkTransaccional();

        var sut = CrearSut(
            usuario: EvaluacionMother.UsuarioAutenticado(evaluadorId),
            asignacionRepo: asignacionRepo,
            convocatoriaClient: convocatoriaClient,
            bloqueadorRubrica: bloqueador,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new GuardarBorradorEvaluacionCommand(
                asignacion.Id,
                [new DatosCalificacionCriterioCommand(c1.Id, 16.00m, null)]),
            CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>()
            .Where(ex => ex.Codigo == DependenciaNoDisponibleException.CodigoError && ex.EstadoHttp == 503);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
        await bloqueador.DidNotReceiveWithAnyArgs().BloquearPorPrimeraCalificacionAsync(default, default);
    }

    // HU 8.1 (RF-08): Si MS-PRG no encuentra la convocatoria, lanza CONVOCATORIA_NO_ENCONTRADA (404) sin persistir.
    [Fact]
    public async Task GuardarBorrador_CuandoConvocatoriaNoExisteEnMsPrg_Lanza404YNoPersiste()
    {
        // Arrange (Stub de MS-PRG retornando nulo + Mock de no-persistencia)
        var (_, asignacion, _, c1, _, evaluadorId) = EvaluacionMother.EscenarioEvaluable();
        var asignacionRepo = Substitute.For<IConsultaAsignacionParaEvaluacionRepository>();
        asignacionRepo.ObtenerParaActualizarPorIdAsync(asignacion.Id, Arg.Any<CancellationToken>())
            .Returns(asignacion);
        var convocatoriaClient = EvaluacionMother.ClienteConvocatoriaConVentana(null);
        var uow = EvaluacionMother.UnitOfWorkTransaccional();

        var sut = CrearSut(
            usuario: EvaluacionMother.UsuarioAutenticado(evaluadorId),
            asignacionRepo: asignacionRepo,
            convocatoriaClient: convocatoriaClient,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new GuardarBorradorEvaluacionCommand(
                asignacion.Id,
                [new DatosCalificacionCriterioCommand(c1.Id, 16.00m, null)]),
            CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<ConvocatoriaNoEncontradaException>()
            .Where(ex => ex.Codigo == ConvocatoriaNoEncontradaException.CodigoError && ex.EstadoHttp == 404);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 8.1 (RF-08): Cuando la asignación no existe lanza ASIGNACION_NO_ENCONTRADA (404) sin persistir.
    [Fact]
    public async Task GuardarBorrador_CuandoAsignacionNoExiste_Lanza404YNoPersiste()
    {
        // Arrange (Stub vacío de asignación + Mock de no-persistencia)
        var asignacionRepo = Substitute.For<IConsultaAsignacionParaEvaluacionRepository>();
        asignacionRepo.ObtenerParaActualizarPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns((AsignacionEvaluacion?)null);
        var uow = EvaluacionMother.UnitOfWorkTransaccional();
        var sut = CrearSut(asignacionRepo: asignacionRepo, uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new GuardarBorradorEvaluacionCommand(
                UuidV7.Nuevo(),
                [new DatosCalificacionCriterioCommand(UuidV7.Nuevo(), 10.00m, null)]),
            CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<AsignacionEvaluacionNoEncontradaException>()
            .Where(ex => ex.EstadoHttp == 404);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 8.1 (RF-08): Cuando el comité no existe lanza COMITE_NO_ENCONTRADO (404) sin persistir.
    [Fact]
    public async Task GuardarBorrador_CuandoComiteNoExiste_Lanza404YNoPersiste()
    {
        // Arrange (Stub de asignación + comité nulo + Mock de no-persistencia)
        var (_, asignacion, _, c1, _, evaluadorId) = EvaluacionMother.EscenarioEvaluable();
        var asignacionRepo = Substitute.For<IConsultaAsignacionParaEvaluacionRepository>();
        asignacionRepo.ObtenerParaActualizarPorIdAsync(asignacion.Id, Arg.Any<CancellationToken>())
            .Returns(asignacion);
        var convocatoriaClient = EvaluacionMother.ClienteConvocatoriaConVentana(
            EvaluacionMother.VentanaAbierta(asignacion.ConvocatoriaId));
        var comiteRepo = Substitute.For<IComiteEvaluadorRepository>();
        comiteRepo.ObtenerPorIdAsync(asignacion.ComiteEvaluadorId, Arg.Any<CancellationToken>())
            .Returns((ComiteEvaluador?)null);
        var uow = EvaluacionMother.UnitOfWorkTransaccional();

        var sut = CrearSut(
            usuario: EvaluacionMother.UsuarioAutenticado(evaluadorId),
            asignacionRepo: asignacionRepo,
            convocatoriaClient: convocatoriaClient,
            comiteRepo: comiteRepo,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new GuardarBorradorEvaluacionCommand(
                asignacion.Id,
                [new DatosCalificacionCriterioCommand(c1.Id, 10.00m, null)]),
            CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<ComiteNoEncontradoException>()
            .Where(ex => ex.EstadoHttp == 404);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 8.1 (RF-08): Cuando la rúbrica no existe lanza RUBRICA_NO_ENCONTRADA (404) sin persistir.
    [Fact]
    public async Task GuardarBorrador_CuandoRubricaNoExiste_Lanza404YNoPersiste()
    {
        // Arrange (Stub de asignación y comité + rúbrica nula + Mock de no-persistencia)
        var (comite, asignacion, _, c1, _, evaluadorId) = EvaluacionMother.EscenarioEvaluable();
        var asignacionRepo = Substitute.For<IConsultaAsignacionParaEvaluacionRepository>();
        asignacionRepo.ObtenerParaActualizarPorIdAsync(asignacion.Id, Arg.Any<CancellationToken>())
            .Returns(asignacion);
        var convocatoriaClient = EvaluacionMother.ClienteConvocatoriaConVentana(
            EvaluacionMother.VentanaAbierta(asignacion.ConvocatoriaId));
        var comiteRepo = Substitute.For<IComiteEvaluadorRepository>();
        comiteRepo.ObtenerPorIdAsync(comite.Id, Arg.Any<CancellationToken>())
            .Returns(comite);
        var rubricaRepo = Substitute.For<IConsultaRubricaParaEvaluacionRepository>();
        rubricaRepo.ObtenerPorProgramaYConvocatoriaAsync(comite.ProgramaBecaId, comite.ConvocatoriaId, Arg.Any<CancellationToken>())
            .Returns((RubricaEvaluacion?)null);
        var uow = EvaluacionMother.UnitOfWorkTransaccional();

        var sut = CrearSut(
            usuario: EvaluacionMother.UsuarioAutenticado(evaluadorId),
            asignacionRepo: asignacionRepo,
            convocatoriaClient: convocatoriaClient,
            comiteRepo: comiteRepo,
            rubricaRepo: rubricaRepo,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new GuardarBorradorEvaluacionCommand(
                asignacion.Id,
                [new DatosCalificacionCriterioCommand(c1.Id, 10.00m, null)]),
            CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<RubricaNoEncontradaException>()
            .Where(ex => ex.EstadoHttp == 404);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 8.1 (RF-08 / RN-POS-05): Puntaje fuera de rango del criterio falla en dominio (422) sin guardar ni bloquear rúbrica.
    [Fact]
    public async Task GuardarBorrador_ConPuntajeFueraDeRangoDelCriterio_Lanza422SinGuardarNiBloquear()
    {
        // Arrange (Stubs con escenario válido + Mocks de no-persistencia)
        var (comite, asignacion, rubrica, c1, _, evaluadorId) = EvaluacionMother.EscenarioEvaluable();
        var (asignacionRepo, convocatoriaClient, comiteRepo, rubricaRepo, evaluacionRepo) =
            CrearStubsEscenario(comite, asignacion, rubrica);
        var bloqueador = Substitute.For<IBloqueadorRubricaEvaluacion>();
        var uow = EvaluacionMother.UnitOfWorkTransaccional();

        var sut = CrearSut(
            usuario: EvaluacionMother.UsuarioAutenticado(evaluadorId),
            asignacionRepo: asignacionRepo,
            convocatoriaClient: convocatoriaClient,
            comiteRepo: comiteRepo,
            rubricaRepo: rubricaRepo,
            evaluacionRepo: evaluacionRepo,
            bloqueadorRubrica: bloqueador,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new GuardarBorradorEvaluacionCommand(
                asignacion.Id,
                [new DatosCalificacionCriterioCommand(c1.Id, 25.00m, null)]),
            CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<PuntajeFueraDeRangoException>()
            .Where(ex => ex.EstadoHttp == 422);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
        await bloqueador.DidNotReceiveWithAnyArgs().BloquearPorPrimeraCalificacionAsync(default, default);
    }

    // HU 8.1 (RF-08): Comando inválido falla con ValidationException (EVALUACION_INVALIDA) sin invocar usuario ni persistencia.
    [Fact]
    public async Task GuardarBorrador_ConEntradaInvalida_LanzaValidacionConEvaluacionInvalidaYNoPersiste()
    {
        // Arrange (Dummies de entrada + Mock de unidad de trabajo)
        var usuarioDummy = Substitute.For<IUsuarioActual>();
        var asignacionDummy = Substitute.For<IConsultaAsignacionParaEvaluacionRepository>();
        var uow = EvaluacionMother.UnitOfWorkTransaccional();
        var sut = CrearSut(usuario: usuarioDummy, asignacionRepo: asignacionDummy, uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new GuardarBorradorEvaluacionCommand(UuidV7.Nuevo(), []),
            CancellationToken.None);

        // Assert
        var ex = (await accion.Should().ThrowAsync<ValidationException>()).Which;
        ex.Errors.Should().OnlyContain(e => e.ErrorCode == "EVALUACION_INVALIDA");
        usuarioDummy.ReceivedCalls().Should().BeEmpty();
        asignacionDummy.ReceivedCalls().Should().BeEmpty();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 8.1 (RF-08): Usuario no autenticado rechaza con NO_AUTENTICADO (401) sin persistir.
    [Fact]
    public async Task GuardarBorrador_SinUsuarioAutenticado_Lanza401YNoPersiste()
    {
        // Arrange (Stub de usuario no autenticado + Mock de unidad de trabajo)
        var uow = EvaluacionMother.UnitOfWorkTransaccional();
        var sut = CrearSut(usuario: EvaluacionMother.UsuarioNoAutenticado(), uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new GuardarBorradorEvaluacionCommand(
                UuidV7.Nuevo(),
                [new DatosCalificacionCriterioCommand(UuidV7.Nuevo(), 10.00m, null)]),
            CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<NoAutenticadoException>()
            .Where(ex => ex.EstadoHttp == 401);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 8.1 (RF-08): Un token cancelado propaga OperationCanceledException.
    [Fact]
    public async Task GuardarBorrador_CuandoTokenEstaCancelado_PropagaCancelacion()
    {
        // Arrange (Stub de asignación que propaga cancelación)
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        var asignacionRepo = Substitute.For<IConsultaAsignacionParaEvaluacionRepository>();
        asignacionRepo.ObtenerParaActualizarPorIdAsync(Arg.Any<Guid>(), Arg.Is<CancellationToken>(ct => ct.IsCancellationRequested))
            .Returns<Task<AsignacionEvaluacion?>>(_ => throw new OperationCanceledException(cts.Token));
        var sut = CrearSut(asignacionRepo: asignacionRepo);

        // Act
        var accion = () => sut.HandleAsync(
            new GuardarBorradorEvaluacionCommand(
                UuidV7.Nuevo(),
                [new DatosCalificacionCriterioCommand(UuidV7.Nuevo(), 10.00m, null)]),
            cts.Token);

        // Assert
        await accion.Should().ThrowAsync<OperationCanceledException>();
    }
}
