using System.Text.Json;
using Ascenso.Postulaciones.Application.Consolidacion.Interfaces;
using Ascenso.Postulaciones.Application.Evaluaciones.Comandos.EnviarEvaluacionDefinitiva;
using Ascenso.Postulaciones.Application.Evaluaciones.Interfaces;
using Ascenso.Postulaciones.Application.IntegracionEventos;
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

// RF-08 (HU 8.1): Caso de uso EnviarEvaluacionDefinitivaCommandHandler — envío definitivo, ventana, bloqueo en transacción y consolidación post-commit.
public sealed class EnviarEvaluacionDefinitivaCommandHandlerTests
{
    private static readonly DateTimeOffset _ahora =
        new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);

    private static EnviarEvaluacionDefinitivaCommandHandler CrearSut(
        IUsuarioActual? usuario = null,
        IConsultaAsignacionParaEvaluacionRepository? asignacionRepo = null,
        IConvocatoriaEvaluacionClient? convocatoriaClient = null,
        IEvaluacionRepository? evaluacionRepo = null,
        IComiteEvaluadorRepository? comiteRepo = null,
        IConsultaRubricaParaEvaluacionRepository? rubricaRepo = null,
        IBloqueadorRubricaEvaluacion? bloqueadorRubrica = null,
        IConsolidadorPostulacionEvaluacion? consolidador = null,
        IPublicadorEventosComite? publicadorEventosComite = null,
        IUnitOfWork? uow = null,
        DateTimeOffset? ahora = null)
        => new(
            usuario ?? EvaluacionMother.UsuarioAutenticado(),
            asignacionRepo ?? Substitute.For<IConsultaAsignacionParaEvaluacionRepository>(),
            convocatoriaClient ?? Substitute.For<IConvocatoriaEvaluacionClient>(),
            evaluacionRepo ?? Substitute.For<IEvaluacionRepository>(),
            comiteRepo ?? Substitute.For<IComiteEvaluadorRepository>(),
            rubricaRepo ?? Substitute.For<IConsultaRubricaParaEvaluacionRepository>(),
            bloqueadorRubrica ?? Substitute.For<IBloqueadorRubricaEvaluacion>(),
            consolidador ?? Substitute.For<IConsolidadorPostulacionEvaluacion>(),
            publicadorEventosComite ?? Substitute.For<IPublicadorEventosComite>(),
            uow ?? EvaluacionMother.UnitOfWorkTransaccional(),
            new EnviarEvaluacionDefinitivaCommandValidator(),
            new FakeTimeProvider(ahora ?? _ahora));

    private static (
        IConsultaAsignacionParaEvaluacionRepository AsignacionRepo,
        IConvocatoriaEvaluacionClient ConvocatoriaClient,
        IEvaluacionRepository EvaluacionRepo,
        IComiteEvaluadorRepository ComiteRepo,
        IConsultaRubricaParaEvaluacionRepository RubricaRepo) CrearStubsEscenario(
        ComiteEvaluador comite,
        AsignacionEvaluacion asignacion,
        RubricaEvaluacion rubrica,
        Evaluacion? evaluacion,
        VentanaRevisionConvocatoria? ventana = null)
    {
        var asignacionRepo = Substitute.For<IConsultaAsignacionParaEvaluacionRepository>();
        asignacionRepo.ObtenerParaActualizarPorIdAsync(asignacion.Id, Arg.Any<CancellationToken>())
            .Returns(asignacion);

        var convocatoriaClient = EvaluacionMother.ClienteConvocatoriaConVentana(
            ventana ?? EvaluacionMother.VentanaAbierta(asignacion.ConvocatoriaId));

        var evaluacionRepo = Substitute.For<IEvaluacionRepository>();
        evaluacionRepo.ObtenerParaActualizarPorAsignacionAsync(asignacion.Id, Arg.Any<CancellationToken>())
            .Returns(evaluacion);

        var comiteRepo = Substitute.For<IComiteEvaluadorRepository>();
        comiteRepo.ObtenerPorIdAsync(comite.Id, Arg.Any<CancellationToken>())
            .Returns(comite);

        var rubricaRepo = Substitute.For<IConsultaRubricaParaEvaluacionRepository>();
        rubricaRepo.ObtenerPorProgramaYConvocatoriaAsync(comite.ProgramaBecaId, comite.ConvocatoriaId, Arg.Any<CancellationToken>())
            .Returns(rubrica);

        return (asignacionRepo, convocatoriaClient, evaluacionRepo, comiteRepo, rubricaRepo);
    }

    // HU 8.1 (RF-08 / RF-09): Enviar borrador completo con rúbrica bloqueada confirma en transacción y dispara consolidación post-commit.
    [Fact]
    public async Task EnviarDefinitiva_ConBorradorCompletoYRubricaBloqueada_PersisteYConsolidaPostCommit()
    {
        // Arrange (Stubs de lectura + Mocks de persistencia y consolidación post-commit)
        using var cts = new CancellationTokenSource();
        var (comite, asignacion, rubrica, evaluacion, evaluadorId) =
            EvaluacionMother.EscenarioConBorrador(completo: true, rubricaBloqueada: true);
        var (asignacionRepo, convocatoriaClient, evaluacionRepo, comiteRepo, rubricaRepo) =
            CrearStubsEscenario(comite, asignacion, rubrica, evaluacion);
        var bloqueador = Substitute.For<IBloqueadorRubricaEvaluacion>();
        var consolidador = Substitute.For<IConsolidadorPostulacionEvaluacion>();
        var uow = EvaluacionMother.UnitOfWorkTransaccional();

        var secuencia = new List<string>();
        uow.EjecutarEnTransaccionAsync(Arg.Any<Func<CancellationToken, Task>>(), Arg.Any<CancellationToken>())
            .Returns(async callInfo =>
            {
                secuencia.Add("INICIO_TX");
                await callInfo.Arg<Func<CancellationToken, Task>>()(callInfo.Arg<CancellationToken>());
                secuencia.Add("COMMIT_TX");
            });
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                secuencia.Add("GUARDAR_CAMBIOS");
                return 1;
            });
        consolidador.IntentarConsolidarAutomaticamenteAsync(asignacion.PostulacionId, Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                secuencia.Add("CONSOLIDAR");
                return Task.CompletedTask;
            });

        var sut = CrearSut(
            usuario: EvaluacionMother.UsuarioAutenticado(evaluadorId),
            asignacionRepo: asignacionRepo,
            convocatoriaClient: convocatoriaClient,
            evaluacionRepo: evaluacionRepo,
            comiteRepo: comiteRepo,
            rubricaRepo: rubricaRepo,
            bloqueadorRubrica: bloqueador,
            consolidador: consolidador,
            uow: uow);

        // Act
        var resultado = await sut.HandleAsync(new EnviarEvaluacionDefinitivaCommand(asignacion.Id), cts.Token);

        // Assert
        resultado.Estado.Should().Be("ENVIADA_DEFINITIVA");
        resultado.PuntajeTotalPonderado.Should().Be(77.00m);
        resultado.FechaEnvio.Should().Be(_ahora);
        asignacion.Estado.Should().Be(EstadoAsignacionEvaluacion.Completada);
        secuencia.Should().ContainInOrder("INICIO_TX", "GUARDAR_CAMBIOS", "COMMIT_TX", "CONSOLIDAR");
        await uow.Received(1).GuardarCambiosAsync(cts.Token);
        await bloqueador.DidNotReceiveWithAnyArgs().BloquearPorPrimeraCalificacionAsync(default, default);
        await consolidador.Received(1).IntentarConsolidarAutomaticamenteAsync(asignacion.PostulacionId, cts.Token);
    }

    // HU 8.1 (RF-08 / RN-POS-05 / C5): Si la rúbrica sigue publicada al enviar, bloquea dentro de la misma transacción antes de consolidar.
    [Fact]
    public async Task EnviarDefinitiva_CuandoRubricaSiguePublicada_BloqueaEnTransaccionYConsolidaPostCommit()
    {
        // Arrange (Stubs con rúbrica aún publicada + Mocks para verificar secuencia transaccional)
        using var cts = new CancellationTokenSource();
        var (comite, asignacion, rubrica, evaluacion, evaluadorId) =
            EvaluacionMother.EscenarioConBorrador(completo: true, rubricaBloqueada: false);
        var (asignacionRepo, convocatoriaClient, evaluacionRepo, comiteRepo, rubricaRepo) =
            CrearStubsEscenario(comite, asignacion, rubrica, evaluacion);
        var bloqueador = Substitute.For<IBloqueadorRubricaEvaluacion>();
        var consolidador = Substitute.For<IConsolidadorPostulacionEvaluacion>();
        var uow = EvaluacionMother.UnitOfWorkTransaccional();

        var secuencia = new List<string>();
        uow.EjecutarEnTransaccionAsync(Arg.Any<Func<CancellationToken, Task>>(), Arg.Any<CancellationToken>())
            .Returns(async callInfo =>
            {
                secuencia.Add("INICIO_TX");
                await callInfo.Arg<Func<CancellationToken, Task>>()(callInfo.Arg<CancellationToken>());
                secuencia.Add("COMMIT_TX");
            });
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                secuencia.Add("GUARDAR_CAMBIOS");
                return 1;
            });
        bloqueador.BloquearPorPrimeraCalificacionAsync(rubrica.Id, Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                secuencia.Add("BLOQUEAR_RUBRICA");
                return Task.CompletedTask;
            });
        consolidador.IntentarConsolidarAutomaticamenteAsync(asignacion.PostulacionId, Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                secuencia.Add("CONSOLIDAR");
                return Task.CompletedTask;
            });

        var sut = CrearSut(
            usuario: EvaluacionMother.UsuarioAutenticado(evaluadorId),
            asignacionRepo: asignacionRepo,
            convocatoriaClient: convocatoriaClient,
            evaluacionRepo: evaluacionRepo,
            comiteRepo: comiteRepo,
            rubricaRepo: rubricaRepo,
            bloqueadorRubrica: bloqueador,
            consolidador: consolidador,
            uow: uow);

        // Act
        var resultado = await sut.HandleAsync(new EnviarEvaluacionDefinitivaCommand(asignacion.Id), cts.Token);

        // Assert
        resultado.Estado.Should().Be("ENVIADA_DEFINITIVA");
        secuencia.Should().ContainInOrder("INICIO_TX", "GUARDAR_CAMBIOS", "BLOQUEAR_RUBRICA", "COMMIT_TX", "CONSOLIDAR");
        await bloqueador.Received(1).BloquearPorPrimeraCalificacionAsync(rubrica.Id, cts.Token);
        await consolidador.Received(1).IntentarConsolidarAutomaticamenteAsync(asignacion.PostulacionId, cts.Token);
    }

    // HU 8.1 (RF-08): Permite enviar evaluación definitiva en los límites exactos de inicio y cierre de la ventana.
    [Theory]
    [InlineData(EstadoConvocatoriaExterna.Publicada, true)]
    [InlineData(EstadoConvocatoriaExterna.Publicada, false)]
    [InlineData(EstadoConvocatoriaExterna.Cerrada, true)]
    [InlineData(EstadoConvocatoriaExterna.Cerrada, false)]
    public async Task EnviarDefinitiva_EnLimitesExactosDeVentanaRevision_CompletaEnvio(
        EstadoConvocatoriaExterna estadoConvocatoria,
        bool esLimiteInicio)
    {
        // Arrange (Stubs con ventana en límite exacto + Mock de unidad de trabajo)
        var ahoraLimite = esLimiteInicio
            ? EvaluacionMother.InicioVentanaPorDefecto
            : EvaluacionMother.CierreVentanaPorDefecto;
        var (comite, asignacion, rubrica, evaluacion, evaluadorId) =
            EvaluacionMother.EscenarioConBorrador(completo: true, rubricaBloqueada: true);
        var ventana = EvaluacionMother.VentanaAbierta(asignacion.ConvocatoriaId, estadoConvocatoria);
        var (asignacionRepo, convocatoriaClient, evaluacionRepo, comiteRepo, rubricaRepo) =
            CrearStubsEscenario(comite, asignacion, rubrica, evaluacion, ventana: ventana);
        var uow = EvaluacionMother.UnitOfWorkTransaccional();

        var sut = CrearSut(
            usuario: EvaluacionMother.UsuarioAutenticado(evaluadorId),
            asignacionRepo: asignacionRepo,
            convocatoriaClient: convocatoriaClient,
            evaluacionRepo: evaluacionRepo,
            comiteRepo: comiteRepo,
            rubricaRepo: rubricaRepo,
            uow: uow,
            ahora: ahoraLimite);

        // Act
        var resultado = await sut.HandleAsync(new EnviarEvaluacionDefinitivaCommand(asignacion.Id), CancellationToken.None);

        // Assert
        resultado.Estado.Should().Be("ENVIADA_DEFINITIVA");
        resultado.FechaEnvio.Should().Be(ahoraLimite);
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // HU 8.1 (RF-08): Si la asignación no existe lanza ASIGNACION_NO_ENCONTRADA (404) sin persistir ni consolidar.
    [Fact]
    public async Task EnviarDefinitiva_CuandoAsignacionNoExiste_Lanza404SinPersistirNiConsolidar()
    {
        // Arrange (Stub de asignación retornando nulo + Mocks de no-persistencia/consolidación)
        var asignacionRepo = Substitute.For<IConsultaAsignacionParaEvaluacionRepository>();
        asignacionRepo.ObtenerParaActualizarPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns((AsignacionEvaluacion?)null);
        var consolidador = Substitute.For<IConsolidadorPostulacionEvaluacion>();
        var uow = EvaluacionMother.UnitOfWorkTransaccional();

        var sut = CrearSut(asignacionRepo: asignacionRepo, consolidador: consolidador, uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new EnviarEvaluacionDefinitivaCommand(UuidV7.Nuevo()), CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<AsignacionEvaluacionNoEncontradaException>()
            .Where(ex => ex.Codigo == AsignacionEvaluacionNoEncontradaException.CodigoError && ex.EstadoHttp == 404);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
        await consolidador.DidNotReceiveWithAnyArgs().IntentarConsolidarAutomaticamenteAsync(default, default);
    }

    // HU 8.1 (RF-08): Si el comité asociado no existe lanza COMITE_NO_ENCONTRADO (404) sin persistir ni consolidar.
    [Fact]
    public async Task EnviarDefinitiva_CuandoComiteNoExiste_Lanza404SinPersistirNiConsolidar()
    {
        // Arrange (Stubs con comité nulo + Mocks de no-persistencia/consolidación)
        var (_, asignacion, _, evaluacion, evaluadorId) = EvaluacionMother.EscenarioConBorrador();
        var asignacionRepo = Substitute.For<IConsultaAsignacionParaEvaluacionRepository>();
        asignacionRepo.ObtenerParaActualizarPorIdAsync(asignacion.Id, Arg.Any<CancellationToken>())
            .Returns(asignacion);
        var convocatoriaClient = EvaluacionMother.ClienteConvocatoriaConVentana(
            EvaluacionMother.VentanaAbierta(asignacion.ConvocatoriaId));
        var evaluacionRepo = Substitute.For<IEvaluacionRepository>();
        evaluacionRepo.ObtenerParaActualizarPorAsignacionAsync(asignacion.Id, Arg.Any<CancellationToken>())
            .Returns(evaluacion);
        var comiteRepo = Substitute.For<IComiteEvaluadorRepository>();
        comiteRepo.ObtenerPorIdAsync(asignacion.ComiteEvaluadorId, Arg.Any<CancellationToken>())
            .Returns((ComiteEvaluador?)null);
        var consolidador = Substitute.For<IConsolidadorPostulacionEvaluacion>();
        var uow = EvaluacionMother.UnitOfWorkTransaccional();

        var sut = CrearSut(
            usuario: EvaluacionMother.UsuarioAutenticado(evaluadorId),
            asignacionRepo: asignacionRepo,
            convocatoriaClient: convocatoriaClient,
            evaluacionRepo: evaluacionRepo,
            comiteRepo: comiteRepo,
            consolidador: consolidador,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new EnviarEvaluacionDefinitivaCommand(asignacion.Id), CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<ComiteNoEncontradoException>()
            .Where(ex => ex.Codigo == ComiteNoEncontradoException.CodigoError && ex.EstadoHttp == 404);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
        await consolidador.DidNotReceiveWithAnyArgs().IntentarConsolidarAutomaticamenteAsync(default, default);
    }

    // HU 8.1 (RF-08): Si la rúbrica no existe lanza RUBRICA_NO_ENCONTRADA (404) sin persistir ni consolidar.
    [Fact]
    public async Task EnviarDefinitiva_CuandoRubricaNoExiste_Lanza404SinPersistirNiConsolidar()
    {
        // Arrange (Stubs con rúbrica nula + Mocks de no-persistencia/consolidación)
        var (comite, asignacion, _, evaluacion, evaluadorId) = EvaluacionMother.EscenarioConBorrador();
        var asignacionRepo = Substitute.For<IConsultaAsignacionParaEvaluacionRepository>();
        asignacionRepo.ObtenerParaActualizarPorIdAsync(asignacion.Id, Arg.Any<CancellationToken>())
            .Returns(asignacion);
        var convocatoriaClient = EvaluacionMother.ClienteConvocatoriaConVentana(
            EvaluacionMother.VentanaAbierta(asignacion.ConvocatoriaId));
        var evaluacionRepo = Substitute.For<IEvaluacionRepository>();
        evaluacionRepo.ObtenerParaActualizarPorAsignacionAsync(asignacion.Id, Arg.Any<CancellationToken>())
            .Returns(evaluacion);
        var comiteRepo = Substitute.For<IComiteEvaluadorRepository>();
        comiteRepo.ObtenerPorIdAsync(comite.Id, Arg.Any<CancellationToken>())
            .Returns(comite);
        var rubricaRepo = Substitute.For<IConsultaRubricaParaEvaluacionRepository>();
        rubricaRepo.ObtenerPorProgramaYConvocatoriaAsync(comite.ProgramaBecaId, comite.ConvocatoriaId, Arg.Any<CancellationToken>())
            .Returns((RubricaEvaluacion?)null);
        var consolidador = Substitute.For<IConsolidadorPostulacionEvaluacion>();
        var uow = EvaluacionMother.UnitOfWorkTransaccional();

        var sut = CrearSut(
            usuario: EvaluacionMother.UsuarioAutenticado(evaluadorId),
            asignacionRepo: asignacionRepo,
            convocatoriaClient: convocatoriaClient,
            evaluacionRepo: evaluacionRepo,
            comiteRepo: comiteRepo,
            rubricaRepo: rubricaRepo,
            consolidador: consolidador,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new EnviarEvaluacionDefinitivaCommand(asignacion.Id), CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<RubricaNoEncontradaException>()
            .Where(ex => ex.Codigo == RubricaNoEncontradaException.CodigoError && ex.EstadoHttp == 404);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
        await consolidador.DidNotReceiveWithAnyArgs().IntentarConsolidarAutomaticamenteAsync(default, default);
    }

    // HU 8.1 (RF-08): Si no existe borrador previo lanza EVALUACION_NO_ENCONTRADA (404) sin persistir ni consolidar.
    [Fact]
    public async Task EnviarDefinitiva_CuandoNoExisteBorradorPrevio_Lanza404SinPersistirNiConsolidar()
    {
        // Arrange (Stub de evaluación retornando nulo + Mocks de no-persistencia)
        var (comite, asignacion, rubrica, _, evaluadorId) = EvaluacionMother.EscenarioConBorrador();
        var (asignacionRepo, convocatoriaClient, evaluacionRepo, comiteRepo, rubricaRepo) =
            CrearStubsEscenario(comite, asignacion, rubrica, evaluacion: null);
        var consolidador = Substitute.For<IConsolidadorPostulacionEvaluacion>();
        var uow = EvaluacionMother.UnitOfWorkTransaccional();

        var sut = CrearSut(
            usuario: EvaluacionMother.UsuarioAutenticado(evaluadorId),
            asignacionRepo: asignacionRepo,
            convocatoriaClient: convocatoriaClient,
            evaluacionRepo: evaluacionRepo,
            comiteRepo: comiteRepo,
            rubricaRepo: rubricaRepo,
            consolidador: consolidador,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new EnviarEvaluacionDefinitivaCommand(asignacion.Id), CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<EvaluacionNoEncontradaException>()
            .Where(ex => ex.EstadoHttp == 404);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
        await consolidador.DidNotReceiveWithAnyArgs().IntentarConsolidarAutomaticamenteAsync(default, default);
    }

    // HU 8.1 (RF-08): Si faltan criterios por calificar lanza EVALUACION_INCOMPLETA (422) sin persistir ni consolidar.
    [Fact]
    public async Task EnviarDefinitiva_CuandoFaltanCriterios_Lanza422SinPersistirNiConsolidar()
    {
        // Arrange (Stubs con borrador incompleto + Mocks de no-persistencia)
        var (comite, asignacion, rubrica, evaluacion, evaluadorId) = EvaluacionMother.EscenarioConBorrador(completo: false);
        var (asignacionRepo, convocatoriaClient, evaluacionRepo, comiteRepo, rubricaRepo) =
            CrearStubsEscenario(comite, asignacion, rubrica, evaluacion);
        var consolidador = Substitute.For<IConsolidadorPostulacionEvaluacion>();
        var uow = EvaluacionMother.UnitOfWorkTransaccional();

        var sut = CrearSut(
            usuario: EvaluacionMother.UsuarioAutenticado(evaluadorId),
            asignacionRepo: asignacionRepo,
            convocatoriaClient: convocatoriaClient,
            evaluacionRepo: evaluacionRepo,
            comiteRepo: comiteRepo,
            rubricaRepo: rubricaRepo,
            consolidador: consolidador,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new EnviarEvaluacionDefinitivaCommand(asignacion.Id), CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<EvaluacionIncompletaException>()
            .Where(ex => ex.EstadoHttp == 422);
        asignacion.Estado.Should().Be(EstadoAsignacionEvaluacion.EnProgreso);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
        await consolidador.DidNotReceiveWithAnyArgs().IntentarConsolidarAutomaticamenteAsync(default, default);
    }

    // HU 8.1 (RF-08): Si la evaluación ya fue enviada definitiva lanza EVALUACION_YA_ENVIADA (409) sin persistir ni consolidar.
    [Fact]
    public async Task EnviarDefinitiva_CuandoEvaluacionYaFueEnviada_Lanza409SinPersistirNiConsolidar()
    {
        // Arrange (Stubs con evaluación ya enviada + Mocks de no-persistencia)
        var (comite, asignacion, rubrica, evaluacion, evaluadorId) = EvaluacionMother.EscenarioConBorrador();
        evaluacion.EnviarDefinitiva(rubrica, asignacion.FechaLimiteEvaluacion, _ahora.AddHours(-1), evaluadorId);
        asignacion.CompletarEvaluacion(_ahora.AddHours(-1), evaluadorId);
        var (asignacionRepo, convocatoriaClient, evaluacionRepo, comiteRepo, rubricaRepo) =
            CrearStubsEscenario(comite, asignacion, rubrica, evaluacion);
        var consolidador = Substitute.For<IConsolidadorPostulacionEvaluacion>();
        var uow = EvaluacionMother.UnitOfWorkTransaccional();

        var sut = CrearSut(
            usuario: EvaluacionMother.UsuarioAutenticado(evaluadorId),
            asignacionRepo: asignacionRepo,
            convocatoriaClient: convocatoriaClient,
            evaluacionRepo: evaluacionRepo,
            comiteRepo: comiteRepo,
            rubricaRepo: rubricaRepo,
            consolidador: consolidador,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new EnviarEvaluacionDefinitivaCommand(asignacion.Id), CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<EvaluacionYaEnviadaException>()
            .Where(ex => ex.EstadoHttp == 409);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
        await consolidador.DidNotReceiveWithAnyArgs().IntentarConsolidarAutomaticamenteAsync(default, default);
    }

    // HU 8.1 (RF-08): Si venció la fecha límite de la asignación lanza PLAZO_EVALUACION_VENCIDO (409) sin persistir.
    [Fact]
    public async Task EnviarDefinitiva_CuandoPlazoAsignacionVencio_Lanza409SinPersistir()
    {
        // Arrange (Stubs con ventana abierta pero fecha límite individual vencida + Mock de no-persistencia)
        var limiteIndividual = _ahora.AddHours(-2);
        var (comite, asignacion, rubrica, evaluacion, evaluadorId) =
            EvaluacionMother.EscenarioConBorrador(fechaLimite: limiteIndividual);
        var (asignacionRepo, convocatoriaClient, evaluacionRepo, comiteRepo, rubricaRepo) =
            CrearStubsEscenario(comite, asignacion, rubrica, evaluacion);
        var uow = EvaluacionMother.UnitOfWorkTransaccional();

        var sut = CrearSut(
            usuario: EvaluacionMother.UsuarioAutenticado(evaluadorId),
            asignacionRepo: asignacionRepo,
            convocatoriaClient: convocatoriaClient,
            evaluacionRepo: evaluacionRepo,
            comiteRepo: comiteRepo,
            rubricaRepo: rubricaRepo,
            uow: uow,
            ahora: _ahora);

        // Act
        var accion = () => sut.HandleAsync(new EnviarEvaluacionDefinitivaCommand(asignacion.Id), CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<PlazoEvaluacionVencidoException>()
            .Where(ex => ex.EstadoHttp == 409);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 8.1 (RF-08 / RN-POS-08): Si la asignación es de otro evaluador rechaza con 403 sin invocar MS-PRG ni persistir.
    [Fact]
    public async Task EnviarDefinitiva_CuandoAsignacionEsDeOtroEvaluador_Lanza403SinInvocarMsPrgNiPersistir()
    {
        // Arrange (Stub de asignación + Dummy de MS-PRG + Mocks de no-persistencia)
        var (_, asignacion, _, _, _) = EvaluacionMother.EscenarioConBorrador();
        var asignacionRepo = Substitute.For<IConsultaAsignacionParaEvaluacionRepository>();
        asignacionRepo.ObtenerParaActualizarPorIdAsync(asignacion.Id, Arg.Any<CancellationToken>())
            .Returns(asignacion);
        var convocatoriaDummy = Substitute.For<IConvocatoriaEvaluacionClient>();
        var consolidador = Substitute.For<IConsolidadorPostulacionEvaluacion>();
        var uow = EvaluacionMother.UnitOfWorkTransaccional();

        var sut = CrearSut(
            usuario: EvaluacionMother.UsuarioAutenticado(UuidV7.Nuevo()),
            asignacionRepo: asignacionRepo,
            convocatoriaClient: convocatoriaDummy,
            consolidador: consolidador,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new EnviarEvaluacionDefinitivaCommand(asignacion.Id), CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<EvaluacionConfidencialException>()
            .Where(ex => ex.EstadoHttp == 403);
        convocatoriaDummy.ReceivedCalls().Should().BeEmpty();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
        await consolidador.DidNotReceiveWithAnyArgs().IntentarConsolidarAutomaticamenteAsync(default, default);
    }

    // HU 8.1 (RF-08): Ventana cerrada, no iniciada o convocatoria cancelada rechazan con 409 sin persistir ni consolidar.
    [Theory]
    [InlineData(EstadoConvocatoriaExterna.Publicada, 1, typeof(PeriodoRevisionCerradoException))]
    [InlineData(EstadoConvocatoriaExterna.Borrador, 0, typeof(PeriodoRevisionNoIniciadoException))]
    [InlineData(EstadoConvocatoriaExterna.Cancelada, 0, typeof(ConvocatoriaCanceladaException))]
    public async Task EnviarDefinitiva_CuandoVentanaNoEstaAbierta_Lanza409YNoPersiste(
        EstadoConvocatoriaExterna estadoConvocatoria,
        int modoTiempo,
        Type excepcionEsperada)
    {
        // Arrange (Stubs con ventana no abierta + Mocks de no-persistencia)
        var (comite, asignacion, rubrica, evaluacion, evaluadorId) = EvaluacionMother.EscenarioConBorrador();
        var ventana = EvaluacionMother.VentanaAbierta(asignacion.ConvocatoriaId, estadoConvocatoria);
        var (asignacionRepo, convocatoriaClient, evaluacionRepo, comiteRepo, rubricaRepo) =
            CrearStubsEscenario(comite, asignacion, rubrica, evaluacion, ventana: ventana);
        var consolidador = Substitute.For<IConsolidadorPostulacionEvaluacion>();
        var uow = EvaluacionMother.UnitOfWorkTransaccional();
        var ahoraPrueba = modoTiempo == 1
            ? EvaluacionMother.CierreVentanaPorDefecto.AddTicks(1)
            : _ahora;

        var sut = CrearSut(
            usuario: EvaluacionMother.UsuarioAutenticado(evaluadorId),
            asignacionRepo: asignacionRepo,
            convocatoriaClient: convocatoriaClient,
            evaluacionRepo: evaluacionRepo,
            comiteRepo: comiteRepo,
            rubricaRepo: rubricaRepo,
            consolidador: consolidador,
            uow: uow,
            ahora: ahoraPrueba);

        // Act
        var accion = () => sut.HandleAsync(new EnviarEvaluacionDefinitivaCommand(asignacion.Id), CancellationToken.None);

        // Assert
        var ex = (await accion.Should().ThrowAsync<DomainException>()).Which;
        ex.Should().BeOfType(excepcionEsperada);
        ex.EstadoHttp.Should().Be(409);
        evaluacion.Estado.Should().Be(EstadoEvaluacion.Borrador);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
        await consolidador.DidNotReceiveWithAnyArgs().IntentarConsolidarAutomaticamenteAsync(default, default);
    }

    // HU 8.1 (RF-08 / DEC-08): Si MS-PRG retorna nulo (404) o no está disponible (503), no persiste ni consolida.
    [Fact]
    public async Task EnviarDefinitiva_CuandoMsPrgFallaOConvocatoriaNoExiste_NoPersisteNiConsolida()
    {
        // Arrange (Stub fail-closed en MS-PRG + Mocks de no-persistencia)
        var (_, asignacion, _, _, evaluadorId) = EvaluacionMother.EscenarioConBorrador();
        var asignacionRepo = Substitute.For<IConsultaAsignacionParaEvaluacionRepository>();
        asignacionRepo.ObtenerParaActualizarPorIdAsync(asignacion.Id, Arg.Any<CancellationToken>())
            .Returns(asignacion);
        var convocatoriaClient = Substitute.For<IConvocatoriaEvaluacionClient>();
        convocatoriaClient.ObtenerVentanaRevisionAsync(asignacion.ConvocatoriaId, Arg.Any<CancellationToken>())
            .Returns<Task<VentanaRevisionConvocatoria?>>(_ => throw new DependenciaNoDisponibleException());
        var consolidador = Substitute.For<IConsolidadorPostulacionEvaluacion>();
        var uow = EvaluacionMother.UnitOfWorkTransaccional();

        var sut = CrearSut(
            usuario: EvaluacionMother.UsuarioAutenticado(evaluadorId),
            asignacionRepo: asignacionRepo,
            convocatoriaClient: convocatoriaClient,
            consolidador: consolidador,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new EnviarEvaluacionDefinitivaCommand(asignacion.Id), CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>()
            .Where(ex => ex.EstadoHttp == 503);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
        await consolidador.DidNotReceiveWithAnyArgs().IntentarConsolidarAutomaticamenteAsync(default, default);
    }

    // HU 8.1 (RF-08): Si MS-PRG retorna nulo para la convocatoria lanza CONVOCATORIA_NO_ENCONTRADA (404) sin persistir.
    [Fact]
    public async Task EnviarDefinitiva_CuandoConvocatoriaNoExisteEnMsPrg_Lanza404SinPersistir()
    {
        // Arrange (Stub de MS-PRG retornando nulo + Mock de no-persistencia)
        var (_, asignacion, _, _, evaluadorId) = EvaluacionMother.EscenarioConBorrador();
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
        var accion = () => sut.HandleAsync(new EnviarEvaluacionDefinitivaCommand(asignacion.Id), CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<ConvocatoriaNoEncontradaException>()
            .Where(ex => ex.EstadoHttp == 404);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 8.1 (RF-08): Comando con AsignacionEvaluacionId vacío falla con VALIDACION_FALLIDA sin consultar ni consolidar.
    [Fact]
    public async Task EnviarDefinitiva_ConEntradaInvalida_LanzaValidacionFallidaSinPersistirNiConsolidar()
    {
        // Arrange (Dummies de entrada + Mocks de no-persistencia)
        var asignacionDummy = Substitute.For<IConsultaAsignacionParaEvaluacionRepository>();
        var consolidador = Substitute.For<IConsolidadorPostulacionEvaluacion>();
        var uow = EvaluacionMother.UnitOfWorkTransaccional();
        var sut = CrearSut(asignacionRepo: asignacionDummy, consolidador: consolidador, uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new EnviarEvaluacionDefinitivaCommand(Guid.Empty), CancellationToken.None);

        // Assert
        var ex = (await accion.Should().ThrowAsync<ValidationException>()).Which;
        ex.Errors.Should().OnlyContain(e => e.ErrorCode == "VALIDACION_FALLIDA");
        asignacionDummy.ReceivedCalls().Should().BeEmpty();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
        await consolidador.DidNotReceiveWithAnyArgs().IntentarConsolidarAutomaticamenteAsync(default, default);
    }

    // HU 8.1 (RF-08): Un token cancelado propaga OperationCanceledException.
    [Fact]
    public async Task EnviarDefinitiva_CuandoTokenEstaCancelado_PropagaCancelacion()
    {
        // Arrange (Stub que propaga cancelación)
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        var asignacionRepo = Substitute.For<IConsultaAsignacionParaEvaluacionRepository>();
        asignacionRepo.ObtenerParaActualizarPorIdAsync(Arg.Any<Guid>(), Arg.Is<CancellationToken>(ct => ct.IsCancellationRequested))
            .Returns<Task<AsignacionEvaluacion?>>(_ => throw new OperationCanceledException(cts.Token));
        var sut = CrearSut(asignacionRepo: asignacionRepo);

        // Act
        var accion = () => sut.HandleAsync(new EnviarEvaluacionDefinitivaCommand(UuidV7.Nuevo()), cts.Token);

        // Assert
        await accion.Should().ThrowAsync<OperationCanceledException>();
    }

    // INT-13 (RF-08 / RF-31 / RN-PLT-05): Tras confirmar la transacción publica EvaluacionCompletada con asignacionId y evaluadorId y sin PII.
    [Fact]
    public async Task EnviarDefinitiva_TrasConfirmarTransaccion_PublicaEvaluacionCompletadaPostCommitYSinPii()
    {
        // Arrange (Stubs + Spy/Mock del publicador de eventos del comité)
        var (comite, asignacion, rubrica, evaluacion, evaluadorId) =
            EvaluacionMother.EscenarioConBorrador(completo: true, rubricaBloqueada: true);
        var (asignacionRepo, convocatoriaClient, evaluacionRepo, comiteRepo, rubricaRepo) =
            CrearStubsEscenario(comite, asignacion, rubrica, evaluacion);

        var secuencia = new List<string>();
        var uow = Substitute.For<IUnitOfWork>();
        uow.EjecutarEnTransaccionAsync(Arg.Any<Func<CancellationToken, Task>>(), Arg.Any<CancellationToken>())
            .Returns(async callInfo =>
            {
                await callInfo.Arg<Func<CancellationToken, Task>>()(callInfo.Arg<CancellationToken>());
                secuencia.Add("COMMIT_TX");
            });

        EvaluacionCompletadaPayload? payloadCapturado = null;
        var publicadorComite = Substitute.For<IPublicadorEventosComite>();
        publicadorComite.PublicarEvaluacionCompletadaAsync(
                Arg.Do<EvaluacionCompletadaPayload>(p =>
                {
                    secuencia.Add("PUBLICAR_EVALUACION_COMPLETADA");
                    payloadCapturado = p;
                }),
                Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var sut = CrearSut(
            usuario: EvaluacionMother.UsuarioAutenticado(evaluadorId),
            asignacionRepo: asignacionRepo,
            convocatoriaClient: convocatoriaClient,
            evaluacionRepo: evaluacionRepo,
            comiteRepo: comiteRepo,
            rubricaRepo: rubricaRepo,
            publicadorEventosComite: publicadorComite,
            uow: uow);

        // Act
        await sut.HandleAsync(new EnviarEvaluacionDefinitivaCommand(asignacion.Id), CancellationToken.None);

        // Assert
        secuencia.Should().Equal("COMMIT_TX", "PUBLICAR_EVALUACION_COMPLETADA");
        await publicadorComite.Received(1).PublicarEvaluacionCompletadaAsync(
            Arg.Any<EvaluacionCompletadaPayload>(),
            Arg.Any<CancellationToken>());
        payloadCapturado.Should().NotBeNull();
        payloadCapturado!.AsignacionEvaluacionId.Should().Be(asignacion.Id);
        payloadCapturado.EvaluadorId.Should().Be(evaluadorId);

        var json = JsonSerializer.Serialize(payloadCapturado);
        json.Should().Contain("\"asignacionEvaluacionId\"");
        json.Should().Contain("\"evaluadorId\"");
        json.Should().NotContain("ingresoFamiliar");
        json.Should().NotContain("cedula");
    }

    // INT-13 (RF-08 / DEC-08): Si la transacción falla antes del commit, no publica EvaluacionCompletada.
    [Fact]
    public async Task EnviarDefinitiva_CuandoFallaTransaccion_NoPublicaEvaluacionCompletada()
    {
        // Arrange (Stub de UoW que falla + Mock del publicador para verificar no-publicación)
        var (comite, asignacion, rubrica, evaluacion, evaluadorId) =
            EvaluacionMother.EscenarioConBorrador(completo: true, rubricaBloqueada: true);
        var (asignacionRepo, convocatoriaClient, evaluacionRepo, comiteRepo, rubricaRepo) =
            CrearStubsEscenario(comite, asignacion, rubrica, evaluacion);

        var uow = Substitute.For<IUnitOfWork>();
        uow.EjecutarEnTransaccionAsync(Arg.Any<Func<CancellationToken, Task>>(), Arg.Any<CancellationToken>())
            .Returns<Task>(_ => throw new ExcepcionConflictoConcurrencia("Conflicto de concurrencia."));
        var publicadorComite = Substitute.For<IPublicadorEventosComite>();

        var sut = CrearSut(
            usuario: EvaluacionMother.UsuarioAutenticado(evaluadorId),
            asignacionRepo: asignacionRepo,
            convocatoriaClient: convocatoriaClient,
            evaluacionRepo: evaluacionRepo,
            comiteRepo: comiteRepo,
            rubricaRepo: rubricaRepo,
            publicadorEventosComite: publicadorComite,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new EnviarEvaluacionDefinitivaCommand(asignacion.Id), CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<ExcepcionConflictoConcurrencia>();
        await publicadorComite.DidNotReceiveWithAnyArgs().PublicarEvaluacionCompletadaAsync(default!, default);
    }
}
