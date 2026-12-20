using Ascenso.Postulaciones.Application.Asignaciones.Comandos.AutorizarExcepcionEvaluadorUnico;
using Ascenso.Postulaciones.Application.Consolidacion.Interfaces;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Application.Tests.Dobles;
using Ascenso.Postulaciones.Application.Tests.ObjectMothers;
using Ascenso.Postulaciones.Domain.Asignaciones.Entidades;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Postulaciones.Agregados;
using FluentAssertions;
using FluentValidation;
using NSubstitute;

namespace Ascenso.Postulaciones.Application.Tests.RF06_Comites;

// RF-06 (HU 6.3, INT-12 y cruces RF-09/RF-39): Caso de uso AutorizarExcepcionEvaluadorUnicoCommandHandler — validación de postulación EN_EVALUACION, autorización, bloqueo por conflicto del decisor y consolidación posterior.
public sealed class AutorizarExcepcionEvaluadorUnicoCommandHandlerTests
{
    private static readonly DateTimeOffset _ahora = new(2026, 11, 26, 16, 0, 0, TimeSpan.Zero);
    private const string JustificacionValida = "Único evaluador especializado disponible en la institución.";

    private static IUsuarioActual CrearUsuarioAutenticado(Guid? usuarioId = null)
    {
        var usuario = Substitute.For<IUsuarioActual>();
        usuario.EstaAutenticado.Returns(true);
        usuario.UsuarioId.Returns(usuarioId ?? UuidV7.Nuevo());
        return usuario;
    }

    private static IPostulacionRepository CrearRepoPostulaciones(Postulacion postulacion)
    {
        var repo = Substitute.For<IPostulacionRepository>();
        repo.ObtenerPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>())
            .Returns(postulacion);
        return repo;
    }

    private static AutorizarExcepcionEvaluadorUnicoCommandHandler CrearSut(
        IUsuarioActual? usuario = null,
        IPostulacionRepository? repoPostulaciones = null,
        IExcepcionEvaluadorUnicoRepository? repoExcepciones = null,
        IAsignacionEvaluacionRepository? repoAsignaciones = null,
        IConsolidadorPostulacionEvaluacion? consolidador = null,
        IVerificadorConflictoInteresDecisor? verificadorConflicto = null,
        IUnitOfWork? uow = null) =>
        new(
            usuario ?? CrearUsuarioAutenticado(),
            repoPostulaciones ?? Substitute.For<IPostulacionRepository>(),
            repoExcepciones ?? Substitute.For<IExcepcionEvaluadorUnicoRepository>(),
            repoAsignaciones ?? Substitute.For<IAsignacionEvaluacionRepository>(),
            consolidador ?? Substitute.For<IConsolidadorPostulacionEvaluacion>(),
            verificadorConflicto ?? Substitute.For<IVerificadorConflictoInteresDecisor>(),
            uow ?? Substitute.For<IUnitOfWork>(),
            new AutorizarExcepcionEvaluadorUnicoCommandValidator(),
            new FakeTimeProvider(_ahora));

    // HU 6.3 (RF-06 / RF-09): Autorizar la excepción persiste el registro inmutable y dispara la consolidación automática después de guardar.
    [Fact]
    public async Task AutorizarExcepcion_ConDatosValidosYSinConflicto_PersisteYConsolidaDespuesDeGuardar()
    {
        // Arrange (Stubs de lectura + Mocks de escritura y consolidación)
        var decisorId = UuidV7.Nuevo();
        var convocatoriaId = UuidV7.Nuevo();
        var postulacion = PostulacionEvaluacionMother.EnEvaluacion(convocatoriaId: convocatoriaId);
        var repoPostulaciones = CrearRepoPostulaciones(postulacion);
        var repoExcepciones = Substitute.For<IExcepcionEvaluadorUnicoRepository>();
        AutorizacionExcepcionEvaluadorUnico? agregada = null;
        repoExcepciones.ObtenerPorPostulacionAsync(postulacion.Id, Arg.Any<CancellationToken>())
            .Returns((AutorizacionExcepcionEvaluadorUnico?)null);
        repoExcepciones.AgregarAsync(
                Arg.Do<AutorizacionExcepcionEvaluadorUnico>(a => agregada = a),
                Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        var repoAsignaciones = Substitute.For<IAsignacionEvaluacionRepository>();
        repoAsignaciones.ListarVigentesPorPostulacionAsync(postulacion.Id, Arg.Any<CancellationToken>())
            .Returns([]);
        var verificador = Substitute.For<IVerificadorConflictoInteresDecisor>();
        verificador.TieneConflictoEnPostulacionesAsync(
                convocatoriaId,
                decisorId,
                Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Contains(postulacion.Id)),
                Arg.Any<CancellationToken>())
            .Returns(false);
        var consolidador = Substitute.For<IConsolidadorPostulacionEvaluacion>();
        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
        var sut = CrearSut(
            usuario: CrearUsuarioAutenticado(decisorId),
            repoPostulaciones: repoPostulaciones,
            repoExcepciones: repoExcepciones,
            repoAsignaciones: repoAsignaciones,
            consolidador: consolidador,
            verificadorConflicto: verificador,
            uow: uow);

        // Act
        var resultado = await sut.HandleAsync(
            new AutorizarExcepcionEvaluadorUnicoCommand(postulacion.Id, $"  {JustificacionValida}  "),
            CancellationToken.None);

        // Assert
        agregada.Should().NotBeNull();
        await repoExcepciones.Received(1).AgregarAsync(agregada!, Arg.Any<CancellationToken>());
        Received.InOrder(() =>
        {
            uow.GuardarCambiosAsync(Arg.Any<CancellationToken>());
            consolidador.IntentarConsolidarAutomaticamenteAsync(postulacion.Id, Arg.Any<CancellationToken>());
        });
        resultado.Id.Should().Be(agregada!.Id);
        resultado.PostulacionId.Should().Be(postulacion.Id);
        resultado.Justificacion.Should().Be(JustificacionValida);
        resultado.UsuarioAutorizadorId.Should().Be(decisorId);
        resultado.FechaAutorizacion.Should().Be(_ahora);
    }

    // HU 6.3 (RF-06 / INT-12 / RN-POS-04): Si la postulación no existe, rechaza con 404 POSTULACION_NO_ENCONTRADA sin persistir ni consolidar.
    [Fact]
    public async Task AutorizarExcepcion_CuandoPostulacionNoExiste_LanzaPostulacionNoEncontradaYNoPersisteNiConsolida()
    {
        // Arrange (Stub nulo de postulación + Mocks de salida)
        var postulacionInexistenteId = UuidV7.Nuevo();
        var repoPostulaciones = Substitute.For<IPostulacionRepository>();
        repoPostulaciones.ObtenerPorIdAsync(postulacionInexistenteId, Arg.Any<CancellationToken>())
            .Returns((Postulacion?)null);
        var repoExcepciones = Substitute.For<IExcepcionEvaluadorUnicoRepository>();
        var consolidador = Substitute.For<IConsolidadorPostulacionEvaluacion>();
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            repoPostulaciones: repoPostulaciones,
            repoExcepciones: repoExcepciones,
            consolidador: consolidador,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new AutorizarExcepcionEvaluadorUnicoCommand(postulacionInexistenteId, JustificacionValida),
            CancellationToken.None);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<PostulacionNoEncontradaException>()).Which;
        excepcion.Codigo.Should().Be(PostulacionNoEncontradaException.CodigoError);
        excepcion.EstadoHttp.Should().Be(404);
        await repoExcepciones.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
        await consolidador.DidNotReceiveWithAnyArgs().IntentarConsolidarAutomaticamenteAsync(default, default);
    }

    // HU 6.3 (RF-06 / INT-12 / RN-POS-04): Si la postulación no está en estado EN_EVALUACION, rechaza con 409 POSTULACION_NO_EN_EVALUACION sin persistir ni consolidar.
    [Theory]
    [InlineData(EstadoPostulacion.Recibida)]
    [InlineData(EstadoPostulacion.EnVerificacion)]
    [InlineData(EstadoPostulacion.NoElegible)]
    [InlineData(EstadoPostulacion.Retirada)]
    public async Task AutorizarExcepcion_CuandoPostulacionNoEstaEnEvaluacion_LanzaPostulacionNoEnEvaluacionYNoPersisteNiConsolida(
        EstadoPostulacion estadoInvalido)
    {
        // Arrange (Stub de postulación en estado inválido + Mocks de salida)
        var postulacion = PostulacionEvaluacionMother.EnEstado(estadoInvalido);
        var repoPostulaciones = CrearRepoPostulaciones(postulacion);
        var repoExcepciones = Substitute.For<IExcepcionEvaluadorUnicoRepository>();
        var consolidador = Substitute.For<IConsolidadorPostulacionEvaluacion>();
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            repoPostulaciones: repoPostulaciones,
            repoExcepciones: repoExcepciones,
            consolidador: consolidador,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new AutorizarExcepcionEvaluadorUnicoCommand(postulacion.Id, JustificacionValida),
            CancellationToken.None);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<PostulacionNoEnEvaluacionException>()).Which;
        excepcion.Codigo.Should().Be(PostulacionNoEnEvaluacionException.CodigoError);
        excepcion.EstadoHttp.Should().Be(409);
        await repoExcepciones.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
        await consolidador.DidNotReceiveWithAnyArgs().IntentarConsolidarAutomaticamenteAsync(default, default);
    }

    // HU 6.3 (RF-06 / RF-39 / RN-POS-06): Si el decisor tiene conflicto sobre la postulación (con 1 vigente), bloquea con 403 sin persistir ni consolidar.
    [Fact]
    public async Task AutorizarExcepcion_CuandoDecisorTieneConflictoConUnaVigente_LanzaConflictoDecisorYNoPersiste()
    {
        // Arrange (Stub de postulación, asignación vigente y verificador con conflicto + Mocks de no-persistencia)
        var decisorId = UuidV7.Nuevo();
        var evaluadorId = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(jefaturaUsuarioId: evaluadorId);
        var postulacion = PostulacionEvaluacionMother.EnEvaluacion(
            convocatoriaId: comite.ConvocatoriaId,
            programaBecaId: comite.ProgramaBecaId);
        var vigente = AsignacionEvaluacionMother.Pendiente(comite, evaluadorId, postulacion.Id);
        var repoPostulaciones = CrearRepoPostulaciones(postulacion);
        var repoExcepciones = Substitute.For<IExcepcionEvaluadorUnicoRepository>();
        repoExcepciones.ObtenerPorPostulacionAsync(postulacion.Id, Arg.Any<CancellationToken>())
            .Returns((AutorizacionExcepcionEvaluadorUnico?)null);
        var repoAsignaciones = Substitute.For<IAsignacionEvaluacionRepository>();
        repoAsignaciones.ListarVigentesPorPostulacionAsync(postulacion.Id, Arg.Any<CancellationToken>())
            .Returns([vigente]);
        var verificador = Substitute.For<IVerificadorConflictoInteresDecisor>();
        verificador.TieneConflictoEnPostulacionesAsync(
                comite.ConvocatoriaId,
                decisorId,
                Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Contains(postulacion.Id)),
                Arg.Any<CancellationToken>())
            .Returns(true);
        var consolidador = Substitute.For<IConsolidadorPostulacionEvaluacion>();
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            usuario: CrearUsuarioAutenticado(decisorId),
            repoPostulaciones: repoPostulaciones,
            repoExcepciones: repoExcepciones,
            repoAsignaciones: repoAsignaciones,
            consolidador: consolidador,
            verificadorConflicto: verificador,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new AutorizarExcepcionEvaluadorUnicoCommand(postulacion.Id, JustificacionValida),
            CancellationToken.None);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<ConflictoInteresDecisorExcepcionEvaluadorUnicoException>()).Which;
        excepcion.Codigo.Should().Be(ConflictoInteresDecisorExcepcionEvaluadorUnicoException.CodigoError);
        excepcion.EstadoHttp.Should().Be(403);
        await repoExcepciones.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
        await consolidador.DidNotReceiveWithAnyArgs().IntentarConsolidarAutomaticamenteAsync(default, default);
    }

    // HU 6.3 (RF-06 / RF-39 / INT-12 / RN-POS-06): Con 0 vigentes, usa directamente postulacion.ConvocatoriaId para verificar conflicto del decisor y bloquea con 403.
    [Fact]
    public async Task AutorizarExcepcion_CuandoDecisorTieneConflictoConCeroVigentes_BloqueaCon403YNoPersiste()
    {
        // Arrange (Stub de postulación con 0 vigentes + Stub de verificador con conflicto)
        var decisorId = UuidV7.Nuevo();
        var convocatoriaId = UuidV7.Nuevo();
        var postulacion = PostulacionEvaluacionMother.EnEvaluacion(convocatoriaId: convocatoriaId);
        var repoPostulaciones = CrearRepoPostulaciones(postulacion);
        var repoExcepciones = Substitute.For<IExcepcionEvaluadorUnicoRepository>();
        repoExcepciones.ObtenerPorPostulacionAsync(postulacion.Id, Arg.Any<CancellationToken>())
            .Returns((AutorizacionExcepcionEvaluadorUnico?)null);
        var repoAsignaciones = Substitute.For<IAsignacionEvaluacionRepository>();
        repoAsignaciones.ListarVigentesPorPostulacionAsync(postulacion.Id, Arg.Any<CancellationToken>())
            .Returns([]);
        var verificador = Substitute.For<IVerificadorConflictoInteresDecisor>();
        verificador.TieneConflictoEnPostulacionesAsync(
                convocatoriaId,
                decisorId,
                Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Contains(postulacion.Id)),
                Arg.Any<CancellationToken>())
            .Returns(true);
        var consolidador = Substitute.For<IConsolidadorPostulacionEvaluacion>();
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            usuario: CrearUsuarioAutenticado(decisorId),
            repoPostulaciones: repoPostulaciones,
            repoExcepciones: repoExcepciones,
            repoAsignaciones: repoAsignaciones,
            consolidador: consolidador,
            verificadorConflicto: verificador,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new AutorizarExcepcionEvaluadorUnicoCommand(postulacion.Id, JustificacionValida),
            CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<ConflictoInteresDecisorExcepcionEvaluadorUnicoException>();
        await repoExcepciones.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
        await consolidador.DidNotReceiveWithAnyArgs().IntentarConsolidarAutomaticamenteAsync(default, default);
    }

    // HU 6.3 (RF-06 / RF-39): Un conflicto del decisor sobre postulación P no impide autorizar excepción sobre otra postulación Q.
    [Fact]
    public async Task AutorizarExcepcion_CuandoDecisorSoloTieneConflictoEnOtraPostulacion_PermiteAutorizarEnPostulacionSinConflicto()
    {
        // Arrange (Stub de verificador que no reporta conflicto sobre postulacionQ)
        var decisorId = UuidV7.Nuevo();
        var evaluadorId = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(jefaturaUsuarioId: evaluadorId);
        var postulacionQ = PostulacionEvaluacionMother.EnEvaluacion(
            convocatoriaId: comite.ConvocatoriaId,
            programaBecaId: comite.ProgramaBecaId);
        var vigenteQ = AsignacionEvaluacionMother.Pendiente(comite, evaluadorId, postulacionQ.Id);
        var repoPostulaciones = CrearRepoPostulaciones(postulacionQ);
        var repoExcepciones = Substitute.For<IExcepcionEvaluadorUnicoRepository>();
        repoExcepciones.ObtenerPorPostulacionAsync(postulacionQ.Id, Arg.Any<CancellationToken>())
            .Returns((AutorizacionExcepcionEvaluadorUnico?)null);
        var repoAsignaciones = Substitute.For<IAsignacionEvaluacionRepository>();
        repoAsignaciones.ListarVigentesPorPostulacionAsync(postulacionQ.Id, Arg.Any<CancellationToken>())
            .Returns([vigenteQ]);
        var verificador = Substitute.For<IVerificadorConflictoInteresDecisor>();
        verificador.TieneConflictoEnPostulacionesAsync(
                comite.ConvocatoriaId,
                decisorId,
                Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Contains(postulacionQ.Id)),
                Arg.Any<CancellationToken>())
            .Returns(false);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            usuario: CrearUsuarioAutenticado(decisorId),
            repoPostulaciones: repoPostulaciones,
            repoExcepciones: repoExcepciones,
            repoAsignaciones: repoAsignaciones,
            verificadorConflicto: verificador,
            uow: uow);

        // Act
        var resultado = await sut.HandleAsync(
            new AutorizarExcepcionEvaluadorUnicoCommand(postulacionQ.Id, JustificacionValida),
            CancellationToken.None);

        // Assert
        resultado.PostulacionId.Should().Be(postulacionQ.Id);
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // HU 6.3 (RF-06): Si ya existe excepción para la postulación, lanza 409 EXCEPCION_YA_AUTORIZADA sin persistir ni consolidar.
    [Fact]
    public async Task AutorizarExcepcion_CuandoYaExisteExcepcion_LanzaYaAutorizadaYNoPersisteNiConsolida()
    {
        // Arrange (Stub con excepción previa + Mocks de no-persistencia y no-consolidación)
        var postulacion = PostulacionEvaluacionMother.EnEvaluacion();
        var existente = AutorizacionExcepcionEvaluadorUnico.Crear(
            postulacion.Id,
            JustificacionValida,
            _ahora.AddHours(-2),
            UuidV7.Nuevo(),
            UuidV7.Nuevo());
        var repoPostulaciones = CrearRepoPostulaciones(postulacion);
        var repoExcepciones = Substitute.For<IExcepcionEvaluadorUnicoRepository>();
        repoExcepciones.ObtenerPorPostulacionAsync(postulacion.Id, Arg.Any<CancellationToken>())
            .Returns(existente);
        var repoAsignaciones = Substitute.For<IAsignacionEvaluacionRepository>();
        repoAsignaciones.ListarVigentesPorPostulacionAsync(postulacion.Id, Arg.Any<CancellationToken>())
            .Returns([]);
        var consolidador = Substitute.For<IConsolidadorPostulacionEvaluacion>();
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            repoPostulaciones: repoPostulaciones,
            repoExcepciones: repoExcepciones,
            repoAsignaciones: repoAsignaciones,
            consolidador: consolidador,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new AutorizarExcepcionEvaluadorUnicoCommand(postulacion.Id, JustificacionValida),
            CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<ExcepcionEvaluadorUnicoYaAutorizadaException>();
        await repoExcepciones.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
        await consolidador.DidNotReceiveWithAnyArgs().IntentarConsolidarAutomaticamenteAsync(default, default);
    }

    // HU 6.3 (RF-06 / RN-POS-04): Si la postulación ya tiene 2 asignaciones vigentes, rechaza con 422 EXCEPCION_NO_APLICABLE sin persistir.
    [Fact]
    public async Task AutorizarExcepcion_CuandoYaTieneDosVigentes_LanzaNoAplicableYNoPersisteNiConsolida()
    {
        // Arrange (Stub con 2 asignaciones vigentes + Mocks de no-persistencia)
        var eval1 = UuidV7.Nuevo();
        var eval2 = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            jefaturaUsuarioId: eval1,
            evaluadoresAdicionalesIds: [eval2]);
        var postulacion = PostulacionEvaluacionMother.EnEvaluacion(
            convocatoriaId: comite.ConvocatoriaId,
            programaBecaId: comite.ProgramaBecaId);
        var vigentes = new[]
        {
            AsignacionEvaluacionMother.Pendiente(comite, eval1, postulacion.Id),
            AsignacionEvaluacionMother.Pendiente(comite, eval2, postulacion.Id)
        };
        var repoPostulaciones = CrearRepoPostulaciones(postulacion);
        var repoExcepciones = Substitute.For<IExcepcionEvaluadorUnicoRepository>();
        repoExcepciones.ObtenerPorPostulacionAsync(postulacion.Id, Arg.Any<CancellationToken>())
            .Returns((AutorizacionExcepcionEvaluadorUnico?)null);
        var repoAsignaciones = Substitute.For<IAsignacionEvaluacionRepository>();
        repoAsignaciones.ListarVigentesPorPostulacionAsync(postulacion.Id, Arg.Any<CancellationToken>())
            .Returns(vigentes);
        var consolidador = Substitute.For<IConsolidadorPostulacionEvaluacion>();
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            repoPostulaciones: repoPostulaciones,
            repoExcepciones: repoExcepciones,
            repoAsignaciones: repoAsignaciones,
            consolidador: consolidador,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new AutorizarExcepcionEvaluadorUnicoCommand(postulacion.Id, JustificacionValida),
            CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<ExcepcionEvaluadorUnicoNoAplicableException>();
        await repoExcepciones.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
        await consolidador.DidNotReceiveWithAnyArgs().IntentarConsolidarAutomaticamenteAsync(default, default);
    }

    // HU 6.3 (RF-06): Entrada inválida (postulacionId vacío o justificación corta) falla sin invocar puertos ni consolidar.
    [Fact]
    public async Task AutorizarExcepcion_ConEntradaInvalida_LanzaValidacionSinInvocarPuertos()
    {
        // Arrange (Dummies de puertos + Mocks de salida)
        var usuarioDummy = Substitute.For<IUsuarioActual>();
        var repoPostulacionesDummy = Substitute.For<IPostulacionRepository>();
        var repoExcepcionesDummy = Substitute.For<IExcepcionEvaluadorUnicoRepository>();
        var consolidador = Substitute.For<IConsolidadorPostulacionEvaluacion>();
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            usuario: usuarioDummy,
            repoPostulaciones: repoPostulacionesDummy,
            repoExcepciones: repoExcepcionesDummy,
            consolidador: consolidador,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new AutorizarExcepcionEvaluadorUnicoCommand(Guid.Empty, "corta"),
            CancellationToken.None);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<ValidationException>()).Which;
        excepcion.Errors.Should().Contain(e =>
            e.PropertyName == nameof(AutorizarExcepcionEvaluadorUnicoCommand.PostulacionId)
            && e.ErrorCode == "VALIDACION_FALLIDA");
        excepcion.Errors.Should().Contain(e =>
            e.PropertyName == nameof(AutorizarExcepcionEvaluadorUnicoCommand.Justificacion)
            && e.ErrorCode == JustificacionExcepcionInvalidaException.CodigoError);
        usuarioDummy.ReceivedCalls().Should().BeEmpty();
        repoPostulacionesDummy.ReceivedCalls().Should().BeEmpty();
        repoExcepcionesDummy.ReceivedCalls().Should().BeEmpty();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
        await consolidador.DidNotReceiveWithAnyArgs().IntentarConsolidarAutomaticamenteAsync(default, default);
    }

    // HU 6.3 (RF-06): Sin usuario autenticado rechaza con 401 NO_AUTENTICADO sin tocar repositorios ni consolidar.
    [Fact]
    public async Task AutorizarExcepcion_SinUsuarioAutenticado_LanzaNoAutenticadoYNoPersiste()
    {
        // Arrange (Stub no autenticado + Dummies de repositorios + Mocks de salida)
        var usuario = Substitute.For<IUsuarioActual>();
        usuario.EstaAutenticado.Returns(false);
        var repoPostulacionesDummy = Substitute.For<IPostulacionRepository>();
        var repoExcepcionesDummy = Substitute.For<IExcepcionEvaluadorUnicoRepository>();
        var consolidador = Substitute.For<IConsolidadorPostulacionEvaluacion>();
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            usuario: usuario,
            repoPostulaciones: repoPostulacionesDummy,
            repoExcepciones: repoExcepcionesDummy,
            consolidador: consolidador,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new AutorizarExcepcionEvaluadorUnicoCommand(UuidV7.Nuevo(), JustificacionValida),
            CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<NoAutenticadoException>();
        repoPostulacionesDummy.ReceivedCalls().Should().BeEmpty();
        repoExcepcionesDummy.ReceivedCalls().Should().BeEmpty();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
        await consolidador.DidNotReceiveWithAnyArgs().IntentarConsolidarAutomaticamenteAsync(default, default);
    }
}
