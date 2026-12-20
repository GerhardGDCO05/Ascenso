using System.Text.Json;
using Ascenso.Postulaciones.Application.Asignaciones.Comandos.AsignarEvaluadoresPostulacion;
using Ascenso.Postulaciones.Application.IntegracionEventos;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Application.Tests.Dobles;
using Ascenso.Postulaciones.Application.Tests.ObjectMothers;
using Ascenso.Postulaciones.Domain.Asignaciones.Agregados;
using Ascenso.Postulaciones.Domain.Asignaciones.Entidades;
using Ascenso.Postulaciones.Domain.Comites.Agregados;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Postulaciones.Agregados;
using FluentAssertions;
using FluentValidation;
using NSubstitute;

namespace Ascenso.Postulaciones.Application.Tests.RF06_Comites;

// RF-06 (HU 6.2, HU 6.3, INT-12 y cruce RF-39): Caso de uso AsignarEvaluadoresPostulacionCommandHandler — validación de postulación EN_EVALUACION, asignación manual/automática, excepción, exclusión por conflicto y cierre de reemplazos.
public sealed class AsignarEvaluadoresPostulacionCommandHandlerTests
{
    private static readonly DateTimeOffset _ahora = new(2026, 11, 25, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _fechaLimite = new(2026, 12, 10, 23, 59, 59, TimeSpan.Zero);

    private static IUsuarioActual CrearUsuarioAutenticado(Guid? usuarioId = null)
    {
        var usuario = Substitute.For<IUsuarioActual>();
        usuario.EstaAutenticado.Returns(true);
        usuario.UsuarioId.Returns(usuarioId ?? UuidV7.Nuevo());
        return usuario;
    }

    private static IConflictoInteresRepository CrearRepoConflictosVacio()
    {
        var repo = Substitute.For<IConflictoInteresRepository>();
        repo.ListarUsuariosConConflictoPorPostulacionAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns([]);
        repo.ListarPendientesReemplazoPorPostulacionAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns([]);
        return repo;
    }

    private static IPostulacionRepository CrearRepoPostulaciones(Postulacion postulacion)
    {
        var repo = Substitute.For<IPostulacionRepository>();
        repo.ObtenerPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>())
            .Returns(postulacion);
        return repo;
    }

    private static AsignarEvaluadoresPostulacionCommandHandler CrearSut(
        IUsuarioActual? usuario = null,
        IComiteEvaluadorRepository? repoComites = null,
        IPostulacionRepository? repoPostulaciones = null,
        IAsignacionEvaluacionRepository? repoAsignaciones = null,
        IExcepcionEvaluadorUnicoRepository? repoExcepciones = null,
        IConflictoInteresRepository? repoConflictos = null,
        IPublicadorEventosComite? publicadorEventosComite = null,
        IUnitOfWork? uow = null) =>
        new(
            usuario ?? CrearUsuarioAutenticado(),
            repoComites ?? Substitute.For<IComiteEvaluadorRepository>(),
            repoPostulaciones ?? Substitute.For<IPostulacionRepository>(),
            repoAsignaciones ?? Substitute.For<IAsignacionEvaluacionRepository>(),
            repoExcepciones ?? Substitute.For<IExcepcionEvaluadorUnicoRepository>(),
            repoConflictos ?? CrearRepoConflictosVacio(),
            publicadorEventosComite ?? Substitute.For<IPublicadorEventosComite>(),
            uow ?? Substitute.For<IUnitOfWork>(),
            new AsignarEvaluadoresPostulacionCommandValidator(),
            new FakeTimeProvider(_ahora));

    // HU 6.2 (RF-06 / RN-POS-04): Asignar manualmente a dos evaluadores activos persiste ambas asignaciones PENDIENTE en una transacción.
    [Fact]
    public async Task AsignarEvaluadores_ModoManualConDosActivos_PersisteDosAsignacionesPendientes()
    {
        // Arrange (Stubs de lectura + Spy/Mocks de escritura)
        var eval1 = UuidV7.Nuevo();
        var eval2 = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            jefaturaUsuarioId: eval1,
            evaluadoresAdicionalesIds: [eval2]);
        var postulacion = PostulacionEvaluacionMother.EnEvaluacion(
            convocatoriaId: comite.ConvocatoriaId,
            programaBecaId: comite.ProgramaBecaId);
        var repoComites = Substitute.For<IComiteEvaluadorRepository>();
        repoComites.ObtenerPorIdAsync(comite.Id, Arg.Any<CancellationToken>()).Returns(comite);
        var repoPostulaciones = CrearRepoPostulaciones(postulacion);
        var repoAsignaciones = Substitute.For<IAsignacionEvaluacionRepository>();
        IReadOnlyCollection<AsignacionEvaluacion>? agregadas = null;
        repoAsignaciones.ListarVigentesPorPostulacionAsync(postulacion.Id, Arg.Any<CancellationToken>())
            .Returns([]);
        repoAsignaciones.AgregarRangoAsync(
                Arg.Do<IReadOnlyCollection<AsignacionEvaluacion>>(lista => agregadas = lista),
                Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        var repoExcepciones = Substitute.For<IExcepcionEvaluadorUnicoRepository>();
        repoExcepciones.ObtenerPorPostulacionAsync(postulacion.Id, Arg.Any<CancellationToken>())
            .Returns((AutorizacionExcepcionEvaluadorUnico?)null);
        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(2);
        var sut = CrearSut(
            repoComites: repoComites,
            repoPostulaciones: repoPostulaciones,
            repoAsignaciones: repoAsignaciones,
            repoExcepciones: repoExcepciones,
            uow: uow);
        var comando = new AsignarEvaluadoresPostulacionCommand(
            comite.Id,
            postulacion.Id,
            _fechaLimite,
            UsuariosEvaluadoresIds: [eval1, eval2]);

        // Act
        var resultado = await sut.HandleAsync(comando, CancellationToken.None);

        // Assert
        agregadas.Should().NotBeNull().And.HaveCount(2);
        await repoAsignaciones.Received(1).AgregarRangoAsync(agregadas!, Arg.Any<CancellationToken>());
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
        resultado.PostulacionId.Should().Be(postulacion.Id);
        resultado.Asignaciones.Should().HaveCount(2);
        resultado.Asignaciones.Select(a => a.UsuarioEvaluadorId).Should().Equal(eval1, eval2);
        resultado.Asignaciones.Should().OnlyContain(a => a.Estado == "PENDIENTE");
    }

    // HU 6.2 (RF-06): En modo automático consulta cargas abiertas y asigna a los evaluadores menos cargados.
    [Fact]
    public async Task AsignarEvaluadores_ModoAutomatico_SeleccionaEvaluadoresDeMenorCargaYPersiste()
    {
        // Arrange (Stubs de comité, postulación y cargas + Mocks de escritura)
        var evalCargado = UuidV7.Nuevo();
        var evalMedio = UuidV7.Nuevo();
        var evalLibre = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            jefaturaUsuarioId: evalCargado,
            evaluadoresAdicionalesIds: [evalMedio, evalLibre]);
        var postulacion = PostulacionEvaluacionMother.EnEvaluacion(
            convocatoriaId: comite.ConvocatoriaId,
            programaBecaId: comite.ProgramaBecaId);
        var miembroCargado = comite.Miembros.Single(m => m.UsuarioEvaluadorId == evalCargado);
        var miembroMedio = comite.Miembros.Single(m => m.UsuarioEvaluadorId == evalMedio);
        var repoComites = Substitute.For<IComiteEvaluadorRepository>();
        repoComites.ObtenerPorIdAsync(comite.Id, Arg.Any<CancellationToken>()).Returns(comite);
        var repoPostulaciones = CrearRepoPostulaciones(postulacion);
        var repoAsignaciones = Substitute.For<IAsignacionEvaluacionRepository>();
        repoAsignaciones.ListarVigentesPorPostulacionAsync(postulacion.Id, Arg.Any<CancellationToken>())
            .Returns([]);
        repoAsignaciones.ObtenerCargaPorMiembroAsync(comite.Id, Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, int>
            {
                [miembroCargado.Id] = 4,
                [miembroMedio.Id] = 1
            });
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            repoComites: repoComites,
            repoPostulaciones: repoPostulaciones,
            repoAsignaciones: repoAsignaciones,
            uow: uow);
        var comando = new AsignarEvaluadoresPostulacionCommand(
            comite.Id,
            postulacion.Id,
            _fechaLimite,
            CantidadEvaluadores: 2);

        // Act
        var resultado = await sut.HandleAsync(comando, CancellationToken.None);

        // Assert
        resultado.Asignaciones.Select(a => a.UsuarioEvaluadorId).Should().Equal(evalLibre, evalMedio);
        await repoAsignaciones.Received(1)
            .AgregarRangoAsync(Arg.Is<IReadOnlyCollection<AsignacionEvaluacion>>(l => l.Count == 2), Arg.Any<CancellationToken>());
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // HU 6.3 (RF-06 / RN-POS-04): Con excepción de evaluador único autorizada, permite asignar 1 solo evaluador (manual y automático).
    [Fact]
    public async Task AsignarEvaluadores_ConExcepcionAutorizadaYUnEvaluador_PersisteUnicaAsignacion()
    {
        // Arrange (Stub de postulación y excepción autorizada + Mocks de escritura)
        var evalUnico = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(jefaturaUsuarioId: evalUnico);
        var postulacion = PostulacionEvaluacionMother.EnEvaluacion(
            convocatoriaId: comite.ConvocatoriaId,
            programaBecaId: comite.ProgramaBecaId);
        var excepcion = AutorizacionExcepcionEvaluadorUnico.Crear(
            postulacion.Id,
            "Único especialista disponible en la línea temática.",
            _ahora.AddHours(-1),
            UuidV7.Nuevo(),
            UuidV7.Nuevo());
        var repoComites = Substitute.For<IComiteEvaluadorRepository>();
        repoComites.ObtenerPorIdAsync(comite.Id, Arg.Any<CancellationToken>()).Returns(comite);
        var repoPostulaciones = CrearRepoPostulaciones(postulacion);
        var repoAsignaciones = Substitute.For<IAsignacionEvaluacionRepository>();
        repoAsignaciones.ListarVigentesPorPostulacionAsync(postulacion.Id, Arg.Any<CancellationToken>())
            .Returns([]);
        var repoExcepciones = Substitute.For<IExcepcionEvaluadorUnicoRepository>();
        repoExcepciones.ObtenerPorPostulacionAsync(postulacion.Id, Arg.Any<CancellationToken>())
            .Returns(excepcion);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            repoComites: repoComites,
            repoPostulaciones: repoPostulaciones,
            repoAsignaciones: repoAsignaciones,
            repoExcepciones: repoExcepciones,
            uow: uow);

        // Act
        var resultado = await sut.HandleAsync(
            new AsignarEvaluadoresPostulacionCommand(comite.Id, postulacion.Id, _fechaLimite, [evalUnico]),
            CancellationToken.None);

        // Assert
        resultado.Asignaciones.Should().ContainSingle();
        resultado.Asignaciones[0].UsuarioEvaluadorId.Should().Be(evalUnico);
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // HU 6.2 (RF-06 / RF-39): Al confirmar nuevas asignaciones, cierra los conflictos REEMPLAZO_PENDIENTE en orden cronológico sin exceder las nuevas asignaciones.
    [Fact]
    public async Task AsignarEvaluadores_ConDosConflictosPendientesYUnaAsignacionAdicional_CierraSoloElMasAntiguo()
    {
        // Arrange (Stubs con 2 vigentes previas y 2 conflictos pendientes + Mocks de escritura)
        var eval1 = UuidV7.Nuevo();
        var eval2 = UuidV7.Nuevo();
        var eval3 = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            jefaturaUsuarioId: eval1,
            evaluadoresAdicionalesIds: [eval2, eval3]);
        var postulacion = PostulacionEvaluacionMother.EnEvaluacion(
            convocatoriaId: comite.ConvocatoriaId,
            programaBecaId: comite.ProgramaBecaId);
        var vigentes = new[]
        {
            AsignacionEvaluacionMother.Pendiente(comite, eval1, postulacion.Id),
            AsignacionEvaluacionMother.Pendiente(comite, eval2, postulacion.Id)
        };
        var conflictoMasAntiguo = ConflictoInteresMother.ReemplazoPendiente(
            postulacionId: postulacion.Id,
            convocatoriaId: comite.ConvocatoriaId,
            fechaDeclaracion: _ahora.AddHours(-4));
        var conflictoMasReciente = ConflictoInteresMother.ReemplazoPendiente(
            postulacionId: postulacion.Id,
            convocatoriaId: comite.ConvocatoriaId,
            fechaDeclaracion: _ahora.AddHours(-1));
        var repoComites = Substitute.For<IComiteEvaluadorRepository>();
        repoComites.ObtenerPorIdAsync(comite.Id, Arg.Any<CancellationToken>()).Returns(comite);
        var repoPostulaciones = CrearRepoPostulaciones(postulacion);
        var repoAsignaciones = Substitute.For<IAsignacionEvaluacionRepository>();
        repoAsignaciones.ListarVigentesPorPostulacionAsync(postulacion.Id, Arg.Any<CancellationToken>())
            .Returns(vigentes);
        var repoConflictos = Substitute.For<IConflictoInteresRepository>();
        repoConflictos.ListarUsuariosConConflictoPorPostulacionAsync(postulacion.Id, Arg.Any<CancellationToken>())
            .Returns([]);
        repoConflictos.ListarPendientesReemplazoPorPostulacionAsync(postulacion.Id, Arg.Any<CancellationToken>())
            .Returns([conflictoMasReciente, conflictoMasAntiguo]);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            repoComites: repoComites,
            repoPostulaciones: repoPostulaciones,
            repoAsignaciones: repoAsignaciones,
            repoConflictos: repoConflictos,
            uow: uow);

        // Act
        var resultado = await sut.HandleAsync(
            new AsignarEvaluadoresPostulacionCommand(comite.Id, postulacion.Id, _fechaLimite, [eval3]),
            CancellationToken.None);

        // Assert
        resultado.Asignaciones.Should().ContainSingle();
        conflictoMasAntiguo.EstadoSeguimiento.Should().Be(EstadoSeguimientoConflictoInteres.Reemplazado);
        conflictoMasAntiguo.AsignacionReemplazoId.Should().Be(resultado.Asignaciones[0].Id);
        conflictoMasReciente.EstadoSeguimiento.Should().Be(EstadoSeguimientoConflictoInteres.ReemplazoPendiente);
        conflictoMasReciente.AsignacionReemplazoId.Should().BeNull();
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // HU 6.2 (RF-06 / INT-12): Si el comité no existe, prevalece 404 COMITE_NO_ENCONTRADO antes de consultar postulación, sin persistir ni publicar evento RF-31.
    [Fact]
    public async Task AsignarEvaluadores_CuandoComiteNoExiste_PrevaleceComiteNoEncontradoYNoPersisteNiPublica()
    {
        // Arrange (Stub nulo de comité + Dummy de postulaciones + Mocks de escritura y publicación)
        var comiteId = UuidV7.Nuevo();
        var repoComites = Substitute.For<IComiteEvaluadorRepository>();
        repoComites.ObtenerPorIdAsync(comiteId, Arg.Any<CancellationToken>())
            .Returns((ComiteEvaluador?)null);
        var repoPostulacionesDummy = Substitute.For<IPostulacionRepository>();
        var repoAsignaciones = Substitute.For<IAsignacionEvaluacionRepository>();
        var publicadorComite = Substitute.For<IPublicadorEventosComite>();
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            repoComites: repoComites,
            repoPostulaciones: repoPostulacionesDummy,
            repoAsignaciones: repoAsignaciones,
            publicadorEventosComite: publicadorComite,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new AsignarEvaluadoresPostulacionCommand(comiteId, UuidV7.Nuevo(), _fechaLimite, CantidadEvaluadores: 2),
            CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<ComiteNoEncontradoException>();
        repoPostulacionesDummy.ReceivedCalls().Should().BeEmpty();
        await repoAsignaciones.DidNotReceiveWithAnyArgs().AgregarRangoAsync(default!, default);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
        await publicadorComite.DidNotReceiveWithAnyArgs().PublicarEvaluadoresAsignadosAsync(default!, default);
    }

    // HU 6.2 (RF-06 / INT-12 / RN-POS-04): Si la postulación no existe, rechaza con 404 POSTULACION_NO_ENCONTRADA sin persistir ni publicar evento RF-31.
    [Fact]
    public async Task AsignarEvaluadores_CuandoPostulacionNoExiste_LanzaPostulacionNoEncontradaYNoPersisteNiPublica()
    {
        // Arrange (Stub de comité existente + Stub nulo de postulación + Mocks de salida)
        var eval1 = UuidV7.Nuevo();
        var eval2 = UuidV7.Nuevo();
        var postulacionInexistenteId = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            jefaturaUsuarioId: eval1,
            evaluadoresAdicionalesIds: [eval2]);
        var repoComites = Substitute.For<IComiteEvaluadorRepository>();
        repoComites.ObtenerPorIdAsync(comite.Id, Arg.Any<CancellationToken>()).Returns(comite);
        var repoPostulaciones = Substitute.For<IPostulacionRepository>();
        repoPostulaciones.ObtenerPorIdAsync(postulacionInexistenteId, Arg.Any<CancellationToken>())
            .Returns((Postulacion?)null);
        var repoAsignaciones = Substitute.For<IAsignacionEvaluacionRepository>();
        var publicadorComite = Substitute.For<IPublicadorEventosComite>();
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            repoComites: repoComites,
            repoPostulaciones: repoPostulaciones,
            repoAsignaciones: repoAsignaciones,
            publicadorEventosComite: publicadorComite,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new AsignarEvaluadoresPostulacionCommand(comite.Id, postulacionInexistenteId, _fechaLimite, [eval1, eval2]),
            CancellationToken.None);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<PostulacionNoEncontradaException>()).Which;
        excepcion.Codigo.Should().Be(PostulacionNoEncontradaException.CodigoError);
        excepcion.EstadoHttp.Should().Be(404);
        await repoAsignaciones.DidNotReceiveWithAnyArgs().AgregarRangoAsync(default!, default);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
        await publicadorComite.DidNotReceiveWithAnyArgs().PublicarEvaluadoresAsignadosAsync(default!, default);
    }

    // HU 6.2 (RF-06 / INT-12 / RN-POS-04): Si la postulación pertenece a una convocatoria distinta a la del comité, rechaza con 422 ASIGNACION_INVALIDA sin persistir ni publicar.
    [Fact]
    public async Task AsignarEvaluadores_CuandoPostulacionEsDeOtraConvocatoria_LanzaAsignacionInvalidaYNoPersisteNiPublica()
    {
        // Arrange (Comité en convocatoria A + Postulación en convocatoria B + Mocks de salida)
        var eval1 = UuidV7.Nuevo();
        var eval2 = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            convocatoriaId: UuidV7.Nuevo(),
            jefaturaUsuarioId: eval1,
            evaluadoresAdicionalesIds: [eval2]);
        var postulacionOtraConvocatoria = PostulacionEvaluacionMother.EnEvaluacion(
            convocatoriaId: UuidV7.Nuevo(),
            programaBecaId: comite.ProgramaBecaId);
        var repoComites = Substitute.For<IComiteEvaluadorRepository>();
        repoComites.ObtenerPorIdAsync(comite.Id, Arg.Any<CancellationToken>()).Returns(comite);
        var repoPostulaciones = CrearRepoPostulaciones(postulacionOtraConvocatoria);
        var repoAsignaciones = Substitute.For<IAsignacionEvaluacionRepository>();
        var publicadorComite = Substitute.For<IPublicadorEventosComite>();
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            repoComites: repoComites,
            repoPostulaciones: repoPostulaciones,
            repoAsignaciones: repoAsignaciones,
            publicadorEventosComite: publicadorComite,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new AsignarEvaluadoresPostulacionCommand(comite.Id, postulacionOtraConvocatoria.Id, _fechaLimite, [eval1, eval2]),
            CancellationToken.None);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<AsignacionEvaluacionInvalidaException>()).Which;
        excepcion.Codigo.Should().Be(AsignacionEvaluacionInvalidaException.CodigoError);
        excepcion.EstadoHttp.Should().Be(422);
        await repoAsignaciones.DidNotReceiveWithAnyArgs().AgregarRangoAsync(default!, default);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
        await publicadorComite.DidNotReceiveWithAnyArgs().PublicarEvaluadoresAsignadosAsync(default!, default);
    }

    // HU 6.2 (RF-06 / INT-12 / RN-POS-04): Si la postulación no está en estado EN_EVALUACION, rechaza con 409 POSTULACION_NO_EN_EVALUACION sin persistir ni publicar evento RF-31.
    [Theory]
    [InlineData(EstadoPostulacion.Recibida)]
    [InlineData(EstadoPostulacion.EnVerificacion)]
    [InlineData(EstadoPostulacion.NoElegible)]
    [InlineData(EstadoPostulacion.Retirada)]
    public async Task AsignarEvaluadores_CuandoPostulacionNoEstaEnEvaluacion_LanzaPostulacionNoEnEvaluacionYNoPersisteNiPublica(
        EstadoPostulacion estadoInvalido)
    {
        // Arrange (Stub de postulación en estado inválido + Mocks de salida)
        var eval1 = UuidV7.Nuevo();
        var eval2 = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            jefaturaUsuarioId: eval1,
            evaluadoresAdicionalesIds: [eval2]);
        var postulacion = PostulacionEvaluacionMother.EnEstado(
            estadoInvalido,
            convocatoriaId: comite.ConvocatoriaId,
            programaBecaId: comite.ProgramaBecaId);
        var repoComites = Substitute.For<IComiteEvaluadorRepository>();
        repoComites.ObtenerPorIdAsync(comite.Id, Arg.Any<CancellationToken>()).Returns(comite);
        var repoPostulaciones = CrearRepoPostulaciones(postulacion);
        var repoAsignaciones = Substitute.For<IAsignacionEvaluacionRepository>();
        var publicadorComite = Substitute.For<IPublicadorEventosComite>();
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            repoComites: repoComites,
            repoPostulaciones: repoPostulaciones,
            repoAsignaciones: repoAsignaciones,
            publicadorEventosComite: publicadorComite,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new AsignarEvaluadoresPostulacionCommand(comite.Id, postulacion.Id, _fechaLimite, [eval1, eval2]),
            CancellationToken.None);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<PostulacionNoEnEvaluacionException>()).Which;
        excepcion.Codigo.Should().Be(PostulacionNoEnEvaluacionException.CodigoError);
        excepcion.EstadoHttp.Should().Be(409);
        await repoAsignaciones.DidNotReceiveWithAnyArgs().AgregarRangoAsync(default!, default);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
        await publicadorComite.DidNotReceiveWithAnyArgs().PublicarEvaluadoresAsignadosAsync(default!, default);
    }

    // HU 6.2 (RF-06 / RN-POS-04): Sin excepción, solicitar un solo evaluador rechaza con 422 EVALUACIONES_INSUFICIENTES sin persistir.
    [Fact]
    public async Task AsignarEvaluadores_SinExcepcionYUnSoloEvaluador_LanzaInsuficientesYNoPersiste()
    {
        // Arrange (Stubs sin excepción + Mocks de no-persistencia)
        var eval1 = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(jefaturaUsuarioId: eval1);
        var postulacion = PostulacionEvaluacionMother.EnEvaluacion(
            convocatoriaId: comite.ConvocatoriaId,
            programaBecaId: comite.ProgramaBecaId);
        var repoComites = Substitute.For<IComiteEvaluadorRepository>();
        repoComites.ObtenerPorIdAsync(comite.Id, Arg.Any<CancellationToken>()).Returns(comite);
        var repoPostulaciones = CrearRepoPostulaciones(postulacion);
        var repoAsignaciones = Substitute.For<IAsignacionEvaluacionRepository>();
        repoAsignaciones.ListarVigentesPorPostulacionAsync(postulacion.Id, Arg.Any<CancellationToken>())
            .Returns([]);
        var repoExcepciones = Substitute.For<IExcepcionEvaluadorUnicoRepository>();
        repoExcepciones.ObtenerPorPostulacionAsync(postulacion.Id, Arg.Any<CancellationToken>())
            .Returns((AutorizacionExcepcionEvaluadorUnico?)null);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            repoComites: repoComites,
            repoPostulaciones: repoPostulaciones,
            repoAsignaciones: repoAsignaciones,
            repoExcepciones: repoExcepciones,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new AsignarEvaluadoresPostulacionCommand(comite.Id, postulacion.Id, _fechaLimite, [eval1]),
            CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<EvaluadoresInsuficientesException>();
        await repoAsignaciones.DidNotReceiveWithAnyArgs().AgregarRangoAsync(default!, default);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 6.2 (RF-06 / RF-39): Incluir un evaluador con conflicto declarado en selección manual rechaza con 422 sin persistir.
    [Fact]
    public async Task AsignarEvaluadores_ConEvaluadorEnConflictoInteres_LanzaEvaluadorConConflictoYNoPersiste()
    {
        // Arrange (Stub con conflicto declarado + Mocks de no-persistencia)
        var evalConflicto = UuidV7.Nuevo();
        var evalElegible = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            jefaturaUsuarioId: evalConflicto,
            evaluadoresAdicionalesIds: [evalElegible]);
        var postulacion = PostulacionEvaluacionMother.EnEvaluacion(
            convocatoriaId: comite.ConvocatoriaId,
            programaBecaId: comite.ProgramaBecaId);
        var repoComites = Substitute.For<IComiteEvaluadorRepository>();
        repoComites.ObtenerPorIdAsync(comite.Id, Arg.Any<CancellationToken>()).Returns(comite);
        var repoPostulaciones = CrearRepoPostulaciones(postulacion);
        var repoAsignaciones = Substitute.For<IAsignacionEvaluacionRepository>();
        repoAsignaciones.ListarVigentesPorPostulacionAsync(postulacion.Id, Arg.Any<CancellationToken>())
            .Returns([]);
        var repoConflictos = Substitute.For<IConflictoInteresRepository>();
        repoConflictos.ListarUsuariosConConflictoPorPostulacionAsync(postulacion.Id, Arg.Any<CancellationToken>())
            .Returns([evalConflicto]);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            repoComites: repoComites,
            repoPostulaciones: repoPostulaciones,
            repoAsignaciones: repoAsignaciones,
            repoConflictos: repoConflictos,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new AsignarEvaluadoresPostulacionCommand(
                comite.Id,
                postulacion.Id,
                _fechaLimite,
                [evalConflicto, evalElegible]),
            CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<EvaluadorConConflictoInteresException>();
        await repoAsignaciones.DidNotReceiveWithAnyArgs().AgregarRangoAsync(default!, default);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 6.2 (RF-06): Entrada inválida falla con VALIDACION_FALLIDA sin invocar identidad ni repositorios.
    [Fact]
    public async Task AsignarEvaluadores_ConEntradaInvalida_LanzaValidacionFallidaYNoInvocaPuertos()
    {
        // Arrange (Dummies de puertos + Mock de unidad de trabajo)
        var usuarioDummy = Substitute.For<IUsuarioActual>();
        var comitesDummy = Substitute.For<IComiteEvaluadorRepository>();
        var postulacionesDummy = Substitute.For<IPostulacionRepository>();
        var asignacionesDummy = Substitute.For<IAsignacionEvaluacionRepository>();
        var conflictosDummy = Substitute.For<IConflictoInteresRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            usuario: usuarioDummy,
            repoComites: comitesDummy,
            repoPostulaciones: postulacionesDummy,
            repoAsignaciones: asignacionesDummy,
            repoConflictos: conflictosDummy,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new AsignarEvaluadoresPostulacionCommand(Guid.Empty, Guid.Empty, default),
            CancellationToken.None);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<ValidationException>()).Which;
        excepcion.Errors.Should().OnlyContain(error => error.ErrorCode == "VALIDACION_FALLIDA");
        usuarioDummy.ReceivedCalls().Should().BeEmpty();
        comitesDummy.ReceivedCalls().Should().BeEmpty();
        postulacionesDummy.ReceivedCalls().Should().BeEmpty();
        asignacionesDummy.ReceivedCalls().Should().BeEmpty();
        conflictosDummy.ReceivedCalls().Should().BeEmpty();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 6.2 (RF-06): Sin usuario autenticado rechaza con 401 NO_AUTENTICADO sin tocar repositorios ni persistir.
    [Fact]
    public async Task AsignarEvaluadores_SinUsuarioAutenticado_LanzaNoAutenticadoYNoPersiste()
    {
        // Arrange (Stub no autenticado + Dummies de repositorios + Mock de unidad de trabajo)
        var usuario = Substitute.For<IUsuarioActual>();
        usuario.EstaAutenticado.Returns(false);
        var comitesDummy = Substitute.For<IComiteEvaluadorRepository>();
        var postulacionesDummy = Substitute.For<IPostulacionRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            usuario: usuario,
            repoComites: comitesDummy,
            repoPostulaciones: postulacionesDummy,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new AsignarEvaluadoresPostulacionCommand(
                UuidV7.Nuevo(),
                UuidV7.Nuevo(),
                _fechaLimite,
                CantidadEvaluadores: 2),
            CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<NoAutenticadoException>();
        comitesDummy.ReceivedCalls().Should().BeEmpty();
        postulacionesDummy.ReceivedCalls().Should().BeEmpty();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // INT-05 / INT-12 (RF-06 / RF-31 / RN-PLT-05): Tras confirmar el commit publica un único evento agrupado usando directamente postulacion.CodigoPostulacion, motivo ASIGNACION_INICIAL, DateOnly en UTC-4 y cero PII.
    [Fact]
    public async Task AsignarEvaluadores_AlConfirmarSinConflictosPendientes_PublicaEventoAgrupadoConCodigoPostulacionFechaCaracasYSinPii()
    {
        // Arrange (Stubs de entrada + Spy/Mock del publicador de eventos del comité)
        var eval1 = UuidV7.Nuevo();
        var eval2 = UuidV7.Nuevo();
        var fechaLimiteBordeCaracas = new DateTimeOffset(2026, 12, 20, 23, 59, 59, TimeSpan.FromHours(-4));
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            jefaturaUsuarioId: eval1,
            evaluadoresAdicionalesIds: [eval2]);
        var postulacion = PostulacionEvaluacionMother.EnEvaluacion(
            convocatoriaId: comite.ConvocatoriaId,
            programaBecaId: comite.ProgramaBecaId);

        var repoComites = Substitute.For<IComiteEvaluadorRepository>();
        repoComites.ObtenerPorIdAsync(comite.Id, Arg.Any<CancellationToken>()).Returns(comite);
        var repoPostulaciones = CrearRepoPostulaciones(postulacion);
        var repoAsignaciones = Substitute.For<IAsignacionEvaluacionRepository>();
        repoAsignaciones.ListarVigentesPorPostulacionAsync(postulacion.Id, Arg.Any<CancellationToken>())
            .Returns([]);
        var repoExcepciones = Substitute.For<IExcepcionEvaluadorUnicoRepository>();
        repoExcepciones.ObtenerPorPostulacionAsync(postulacion.Id, Arg.Any<CancellationToken>())
            .Returns((AutorizacionExcepcionEvaluadorUnico?)null);

        EvaluadoresAsignadosAPostulacionPayload? payloadCapturado = null;
        var publicadorComite = Substitute.For<IPublicadorEventosComite>();
        publicadorComite.PublicarEvaluadoresAsignadosAsync(
                Arg.Do<EvaluadoresAsignadosAPostulacionPayload>(p => payloadCapturado = p),
                Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(2);

        var sut = CrearSut(
            repoComites: repoComites,
            repoPostulaciones: repoPostulaciones,
            repoAsignaciones: repoAsignaciones,
            repoExcepciones: repoExcepciones,
            publicadorEventosComite: publicadorComite,
            uow: uow);

        var comando = new AsignarEvaluadoresPostulacionCommand(
            comite.Id,
            postulacion.Id,
            fechaLimiteBordeCaracas,
            UsuariosEvaluadoresIds: [eval1, eval2]);

        // Act
        var dto = await sut.HandleAsync(comando, CancellationToken.None);

        // Assert
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
        await publicadorComite.Received(1).PublicarEvaluadoresAsignadosAsync(
            Arg.Any<EvaluadoresAsignadosAPostulacionPayload>(),
            Arg.Any<CancellationToken>());
        payloadCapturado.Should().NotBeNull();
        payloadCapturado!.ConvocatoriaId.Should().Be(comite.ConvocatoriaId);
        payloadCapturado.ProgramaBecaId.Should().Be(comite.ProgramaBecaId);
        payloadCapturado.NombrePrograma.Should().Be(comite.Nombre);
        payloadCapturado.FechaLimiteEvaluacion.Should().Be(new DateOnly(2026, 12, 20));
        payloadCapturado.Motivo.Should().Be(EvaluadoresAsignadosAPostulacionPayload.MotivoAsignacionInicial);
        payloadCapturado.Asignaciones.Should().HaveCount(2);
        payloadCapturado.Asignaciones.Select(a => a.AsignacionEvaluacionId)
            .Should().Equal(dto.Asignaciones.Select(a => a.Id));
        payloadCapturado.Asignaciones.Select(a => a.EvaluadorId)
            .Should().Equal(eval1, eval2);
        payloadCapturado.Asignaciones.Should().OnlyContain(a => a.CodigoExpediente == postulacion.CodigoPostulacion);

        var json = JsonSerializer.Serialize(payloadCapturado);
        json.Should().NotContain("ingresoFamiliar");
        json.Should().NotContain("cedula");
        json.Should().NotContain("nombrePostulante");
    }

    // INT-05 (RF-06 / DEC-08): Si falla la persistencia antes del commit, nunca se publica el evento de asignación.
    [Fact]
    public async Task AsignarEvaluadores_CuandoFallaCommit_NoPublicaEventoComite()
    {
        // Arrange (Stub de UoW que falla + Mock del publicador para verificar no-publicación)
        var eval1 = UuidV7.Nuevo();
        var eval2 = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            jefaturaUsuarioId: eval1,
            evaluadoresAdicionalesIds: [eval2]);
        var postulacion = PostulacionEvaluacionMother.EnEvaluacion(
            convocatoriaId: comite.ConvocatoriaId,
            programaBecaId: comite.ProgramaBecaId);

        var repoComites = Substitute.For<IComiteEvaluadorRepository>();
        repoComites.ObtenerPorIdAsync(comite.Id, Arg.Any<CancellationToken>()).Returns(comite);
        var repoPostulaciones = CrearRepoPostulaciones(postulacion);
        var repoAsignaciones = Substitute.For<IAsignacionEvaluacionRepository>();
        repoAsignaciones.ListarVigentesPorPostulacionAsync(postulacion.Id, Arg.Any<CancellationToken>())
            .Returns([]);
        var repoExcepciones = Substitute.For<IExcepcionEvaluadorUnicoRepository>();
        repoExcepciones.ObtenerPorPostulacionAsync(postulacion.Id, Arg.Any<CancellationToken>())
            .Returns((AutorizacionExcepcionEvaluadorUnico?)null);

        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>())
            .Returns<Task<int>>(_ => throw new ExcepcionConflictoConcurrencia("Conflicto en BD."));
        var publicadorComite = Substitute.For<IPublicadorEventosComite>();

        var sut = CrearSut(
            repoComites: repoComites,
            repoPostulaciones: repoPostulaciones,
            repoAsignaciones: repoAsignaciones,
            repoExcepciones: repoExcepciones,
            publicadorEventosComite: publicadorComite,
            uow: uow);

        var comando = new AsignarEvaluadoresPostulacionCommand(
            comite.Id,
            postulacion.Id,
            _fechaLimite,
            UsuariosEvaluadoresIds: [eval1, eval2]);

        // Act
        var accion = () => sut.HandleAsync(comando, CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<ExcepcionConflictoConcurrencia>();
        await publicadorComite.DidNotReceiveWithAnyArgs().PublicarEvaluadoresAsignadosAsync(default!, default);
    }
}
