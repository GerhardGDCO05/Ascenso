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
using FluentAssertions;
using FluentValidation;
using NSubstitute;

namespace Ascenso.Postulaciones.Application.Tests.RF06_Comites;

// RF-06 (HU 6.2, HU 6.3 y cruce RF-39): Caso de uso AsignarEvaluadoresPostulacionCommandHandler — asignación manual/automática, excepción, exclusión por conflicto y cierre de reemplazos.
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

    private static AsignarEvaluadoresPostulacionCommandHandler CrearSut(
        IUsuarioActual? usuario = null,
        IComiteEvaluadorRepository? repoComites = null,
        IAsignacionEvaluacionRepository? repoAsignaciones = null,
        IExcepcionEvaluadorUnicoRepository? repoExcepciones = null,
        IConflictoInteresRepository? repoConflictos = null,
        IConsultaCodigoExpedientePostulacion? consultaCodigoExpediente = null,
        IPublicadorEventosComite? publicadorEventosComite = null,
        IUnitOfWork? uow = null) =>
        new(
            usuario ?? CrearUsuarioAutenticado(),
            repoComites ?? Substitute.For<IComiteEvaluadorRepository>(),
            repoAsignaciones ?? Substitute.For<IAsignacionEvaluacionRepository>(),
            repoExcepciones ?? Substitute.For<IExcepcionEvaluadorUnicoRepository>(),
            repoConflictos ?? CrearRepoConflictosVacio(),
            consultaCodigoExpediente ?? Substitute.For<IConsultaCodigoExpedientePostulacion>(),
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
        var postulacionId = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            jefaturaUsuarioId: eval1,
            evaluadoresAdicionalesIds: [eval2]);
        var repoComites = Substitute.For<IComiteEvaluadorRepository>();
        repoComites.ObtenerPorIdAsync(comite.Id, Arg.Any<CancellationToken>()).Returns(comite);
        var repoAsignaciones = Substitute.For<IAsignacionEvaluacionRepository>();
        IReadOnlyCollection<AsignacionEvaluacion>? agregadas = null;
        repoAsignaciones.ListarVigentesPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([]);
        repoAsignaciones.AgregarRangoAsync(
                Arg.Do<IReadOnlyCollection<AsignacionEvaluacion>>(lista => agregadas = lista),
                Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        var repoExcepciones = Substitute.For<IExcepcionEvaluadorUnicoRepository>();
        repoExcepciones.ObtenerPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns((AutorizacionExcepcionEvaluadorUnico?)null);
        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(2);
        var sut = CrearSut(
            repoComites: repoComites,
            repoAsignaciones: repoAsignaciones,
            repoExcepciones: repoExcepciones,
            uow: uow);
        var comando = new AsignarEvaluadoresPostulacionCommand(
            comite.Id,
            postulacionId,
            _fechaLimite,
            UsuariosEvaluadoresIds: [eval1, eval2]);

        // Act
        var resultado = await sut.HandleAsync(comando, CancellationToken.None);

        // Assert
        agregadas.Should().NotBeNull().And.HaveCount(2);
        await repoAsignaciones.Received(1).AgregarRangoAsync(agregadas!, Arg.Any<CancellationToken>());
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
        resultado.PostulacionId.Should().Be(postulacionId);
        resultado.Asignaciones.Should().HaveCount(2);
        resultado.Asignaciones.Select(a => a.UsuarioEvaluadorId).Should().Equal(eval1, eval2);
        resultado.Asignaciones.Should().OnlyContain(a => a.Estado == "PENDIENTE");
    }

    // HU 6.2 (RF-06): En modo automático consulta cargas abiertas y asigna a los evaluadores menos cargados.
    [Fact]
    public async Task AsignarEvaluadores_ModoAutomatico_SeleccionaEvaluadoresDeMenorCargaYPersiste()
    {
        // Arrange (Stubs de comité y cargas + Mocks de escritura)
        var evalCargado = UuidV7.Nuevo();
        var evalMedio = UuidV7.Nuevo();
        var evalLibre = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            jefaturaUsuarioId: evalCargado,
            evaluadoresAdicionalesIds: [evalMedio, evalLibre]);
        var miembroCargado = comite.Miembros.Single(m => m.UsuarioEvaluadorId == evalCargado);
        var miembroMedio = comite.Miembros.Single(m => m.UsuarioEvaluadorId == evalMedio);
        var repoComites = Substitute.For<IComiteEvaluadorRepository>();
        repoComites.ObtenerPorIdAsync(comite.Id, Arg.Any<CancellationToken>()).Returns(comite);
        var repoAsignaciones = Substitute.For<IAsignacionEvaluacionRepository>();
        repoAsignaciones.ListarVigentesPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([]);
        repoAsignaciones.ObtenerCargaPorMiembroAsync(comite.Id, Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, int>
            {
                [miembroCargado.Id] = 4,
                [miembroMedio.Id] = 1
            });
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(repoComites: repoComites, repoAsignaciones: repoAsignaciones, uow: uow);
        var comando = new AsignarEvaluadoresPostulacionCommand(
            comite.Id,
            postulacionId,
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
        // Arrange (Stub de excepción autorizada + Mocks de escritura)
        var evalUnico = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(jefaturaUsuarioId: evalUnico);
        var excepcion = AutorizacionExcepcionEvaluadorUnico.Crear(
            postulacionId,
            "Único especialista disponible en la línea temática.",
            _ahora.AddHours(-1),
            UuidV7.Nuevo(),
            UuidV7.Nuevo());
        var repoComites = Substitute.For<IComiteEvaluadorRepository>();
        repoComites.ObtenerPorIdAsync(comite.Id, Arg.Any<CancellationToken>()).Returns(comite);
        var repoAsignaciones = Substitute.For<IAsignacionEvaluacionRepository>();
        repoAsignaciones.ListarVigentesPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([]);
        var repoExcepciones = Substitute.For<IExcepcionEvaluadorUnicoRepository>();
        repoExcepciones.ObtenerPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns(excepcion);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            repoComites: repoComites,
            repoAsignaciones: repoAsignaciones,
            repoExcepciones: repoExcepciones,
            uow: uow);

        // Act
        var resultado = await sut.HandleAsync(
            new AsignarEvaluadoresPostulacionCommand(comite.Id, postulacionId, _fechaLimite, [evalUnico]),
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
        var postulacionId = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            jefaturaUsuarioId: eval1,
            evaluadoresAdicionalesIds: [eval2, eval3]);
        var vigentes = new[]
        {
            AsignacionEvaluacionMother.Pendiente(comite, eval1, postulacionId),
            AsignacionEvaluacionMother.Pendiente(comite, eval2, postulacionId)
        };
        var conflictoMasAntiguo = ConflictoInteresMother.ReemplazoPendiente(
            postulacionId: postulacionId,
            convocatoriaId: comite.ConvocatoriaId,
            fechaDeclaracion: _ahora.AddHours(-4));
        var conflictoMasReciente = ConflictoInteresMother.ReemplazoPendiente(
            postulacionId: postulacionId,
            convocatoriaId: comite.ConvocatoriaId,
            fechaDeclaracion: _ahora.AddHours(-1));
        var repoComites = Substitute.For<IComiteEvaluadorRepository>();
        repoComites.ObtenerPorIdAsync(comite.Id, Arg.Any<CancellationToken>()).Returns(comite);
        var repoAsignaciones = Substitute.For<IAsignacionEvaluacionRepository>();
        repoAsignaciones.ListarVigentesPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns(vigentes);
        var repoConflictos = Substitute.For<IConflictoInteresRepository>();
        repoConflictos.ListarUsuariosConConflictoPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([]);
        repoConflictos.ListarPendientesReemplazoPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([conflictoMasReciente, conflictoMasAntiguo]);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            repoComites: repoComites,
            repoAsignaciones: repoAsignaciones,
            repoConflictos: repoConflictos,
            uow: uow);

        // Act
        var resultado = await sut.HandleAsync(
            new AsignarEvaluadoresPostulacionCommand(comite.Id, postulacionId, _fechaLimite, [eval3]),
            CancellationToken.None);

        // Assert
        resultado.Asignaciones.Should().ContainSingle();
        conflictoMasAntiguo.EstadoSeguimiento.Should().Be(EstadoSeguimientoConflictoInteres.Reemplazado);
        conflictoMasAntiguo.AsignacionReemplazoId.Should().Be(resultado.Asignaciones[0].Id);
        conflictoMasReciente.EstadoSeguimiento.Should().Be(EstadoSeguimientoConflictoInteres.ReemplazoPendiente);
        conflictoMasReciente.AsignacionReemplazoId.Should().BeNull();
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // HU 6.2 (RF-06): Si el comité no existe, rechaza con 404 COMITE_NO_ENCONTRADO sin persistir.
    [Fact]
    public async Task AsignarEvaluadores_CuandoComiteNoExiste_LanzaComiteNoEncontradoYNoPersiste()
    {
        // Arrange (Stub nulo de comité + Mocks de escritura)
        var comiteId = UuidV7.Nuevo();
        var repoComites = Substitute.For<IComiteEvaluadorRepository>();
        repoComites.ObtenerPorIdAsync(comiteId, Arg.Any<CancellationToken>())
            .Returns((ComiteEvaluador?)null);
        var repoAsignaciones = Substitute.For<IAsignacionEvaluacionRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(repoComites: repoComites, repoAsignaciones: repoAsignaciones, uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new AsignarEvaluadoresPostulacionCommand(comiteId, UuidV7.Nuevo(), _fechaLimite, CantidadEvaluadores: 2),
            CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<ComiteNoEncontradoException>();
        await repoAsignaciones.DidNotReceiveWithAnyArgs().AgregarRangoAsync(default!, default);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 6.2 (RF-06 / RN-POS-04): Sin excepción, solicitar un solo evaluador rechaza con 422 EVALUACIONES_INSUFICIENTES sin persistir.
    [Fact]
    public async Task AsignarEvaluadores_SinExcepcionYUnSoloEvaluador_LanzaInsuficientesYNoPersiste()
    {
        // Arrange (Stubs sin excepción + Mocks de no-persistencia)
        var eval1 = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(jefaturaUsuarioId: eval1);
        var repoComites = Substitute.For<IComiteEvaluadorRepository>();
        repoComites.ObtenerPorIdAsync(comite.Id, Arg.Any<CancellationToken>()).Returns(comite);
        var repoAsignaciones = Substitute.For<IAsignacionEvaluacionRepository>();
        repoAsignaciones.ListarVigentesPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([]);
        var repoExcepciones = Substitute.For<IExcepcionEvaluadorUnicoRepository>();
        repoExcepciones.ObtenerPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns((AutorizacionExcepcionEvaluadorUnico?)null);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            repoComites: repoComites,
            repoAsignaciones: repoAsignaciones,
            repoExcepciones: repoExcepciones,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new AsignarEvaluadoresPostulacionCommand(comite.Id, postulacionId, _fechaLimite, [eval1]),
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
        var postulacionId = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            jefaturaUsuarioId: evalConflicto,
            evaluadoresAdicionalesIds: [evalElegible]);
        var repoComites = Substitute.For<IComiteEvaluadorRepository>();
        repoComites.ObtenerPorIdAsync(comite.Id, Arg.Any<CancellationToken>()).Returns(comite);
        var repoAsignaciones = Substitute.For<IAsignacionEvaluacionRepository>();
        repoAsignaciones.ListarVigentesPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([]);
        var repoConflictos = Substitute.For<IConflictoInteresRepository>();
        repoConflictos.ListarUsuariosConConflictoPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([evalConflicto]);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            repoComites: repoComites,
            repoAsignaciones: repoAsignaciones,
            repoConflictos: repoConflictos,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new AsignarEvaluadoresPostulacionCommand(
                comite.Id,
                postulacionId,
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
        var asignacionesDummy = Substitute.For<IAsignacionEvaluacionRepository>();
        var conflictosDummy = Substitute.For<IConflictoInteresRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            usuario: usuarioDummy,
            repoComites: comitesDummy,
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
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(usuario: usuario, repoComites: comitesDummy, uow: uow);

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
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // INT-05 (RF-06 / RF-31 / RN-PLT-05): Tras confirmar el commit publica un único evento agrupado con motivo ASIGNACION_INICIAL, DateOnly en UTC-4 y cero PII.
    [Fact]
    public async Task AsignarEvaluadores_AlConfirmarSinConflictosPendientes_PublicaEventoAgrupadoConFechaCaracasYSinPii()
    {
        // Arrange (Stubs de entrada + Spy/Mock del publicador de eventos del comité)
        var eval1 = UuidV7.Nuevo();
        var eval2 = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var fechaLimiteBordeCaracas = new DateTimeOffset(2026, 12, 20, 23, 59, 59, TimeSpan.FromHours(-4));
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            jefaturaUsuarioId: eval1,
            evaluadoresAdicionalesIds: [eval2]);

        var repoComites = Substitute.For<IComiteEvaluadorRepository>();
        repoComites.ObtenerPorIdAsync(comite.Id, Arg.Any<CancellationToken>()).Returns(comite);
        var repoAsignaciones = Substitute.For<IAsignacionEvaluacionRepository>();
        repoAsignaciones.ListarVigentesPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([]);
        var repoExcepciones = Substitute.For<IExcepcionEvaluadorUnicoRepository>();
        repoExcepciones.ObtenerPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns((AutorizacionExcepcionEvaluadorUnico?)null);
        var consultaCodigo = Substitute.For<IConsultaCodigoExpedientePostulacion>();
        consultaCodigo.ObtenerCodigoOAlternativoAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns("POST-2026-EXP001");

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
            repoAsignaciones: repoAsignaciones,
            repoExcepciones: repoExcepciones,
            consultaCodigoExpediente: consultaCodigo,
            publicadorEventosComite: publicadorComite,
            uow: uow);

        var comando = new AsignarEvaluadoresPostulacionCommand(
            comite.Id,
            postulacionId,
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
        payloadCapturado.Asignaciones.Should().OnlyContain(a => a.CodigoExpediente == "POST-2026-EXP001");

        var json = JsonSerializer.Serialize(payloadCapturado);
        json.Should().NotContain("ingresoFamiliar");
        json.Should().NotContain("cedula");
        json.Should().NotContain("nombrePostulante");
    }

    // INT-05 (RF-06 / RF-31): Cuando la consulta de expediente no encuentra fila sembrada usa postulacionId en formato canónico (36 caracteres ≤ 40).
    [Fact]
    public async Task AsignarEvaluadores_SinFilaDePostulacionSembrada_UsaFallbackPostulacionIdComoCodigoExpediente()
    {
        // Arrange (Stub sin código sembrado + Spy del publicador)
        var eval1 = UuidV7.Nuevo();
        var eval2 = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            jefaturaUsuarioId: eval1,
            evaluadoresAdicionalesIds: [eval2]);

        var repoComites = Substitute.For<IComiteEvaluadorRepository>();
        repoComites.ObtenerPorIdAsync(comite.Id, Arg.Any<CancellationToken>()).Returns(comite);
        var repoAsignaciones = Substitute.For<IAsignacionEvaluacionRepository>();
        repoAsignaciones.ListarVigentesPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([]);
        var repoExcepciones = Substitute.For<IExcepcionEvaluadorUnicoRepository>();
        repoExcepciones.ObtenerPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns((AutorizacionExcepcionEvaluadorUnico?)null);
        var consultaCodigo = Substitute.For<IConsultaCodigoExpedientePostulacion>();
        consultaCodigo.ObtenerCodigoOAlternativoAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns(string.Empty);

        EvaluadoresAsignadosAPostulacionPayload? payloadCapturado = null;
        var publicadorComite = Substitute.For<IPublicadorEventosComite>();
        publicadorComite.PublicarEvaluadoresAsignadosAsync(
                Arg.Do<EvaluadoresAsignadosAPostulacionPayload>(p => payloadCapturado = p),
                Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var sut = CrearSut(
            repoComites: repoComites,
            repoAsignaciones: repoAsignaciones,
            repoExcepciones: repoExcepciones,
            consultaCodigoExpediente: consultaCodigo,
            publicadorEventosComite: publicadorComite);

        var comando = new AsignarEvaluadoresPostulacionCommand(
            comite.Id,
            postulacionId,
            _fechaLimite,
            UsuariosEvaluadoresIds: [eval1, eval2]);

        // Act
        await sut.HandleAsync(comando, CancellationToken.None);

        // Assert
        payloadCapturado.Should().NotBeNull();
        var esperado = postulacionId.ToString("D");
        esperado.Length.Should().Be(36);
        payloadCapturado!.Asignaciones.Should().OnlyContain(a => a.CodigoExpediente == esperado);
    }

    // INT-05 (RF-06 / DEC-08): Si falla la persistencia antes del commit, nunca se publica el evento de asignación.
    [Fact]
    public async Task AsignarEvaluadores_CuandoFallaCommit_NoPublicaEventoComite()
    {
        // Arrange (Stub de UoW que falla + Mock del publicador para verificar no-publicación)
        var eval1 = UuidV7.Nuevo();
        var eval2 = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            jefaturaUsuarioId: eval1,
            evaluadoresAdicionalesIds: [eval2]);

        var repoComites = Substitute.For<IComiteEvaluadorRepository>();
        repoComites.ObtenerPorIdAsync(comite.Id, Arg.Any<CancellationToken>()).Returns(comite);
        var repoAsignaciones = Substitute.For<IAsignacionEvaluacionRepository>();
        repoAsignaciones.ListarVigentesPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([]);
        var repoExcepciones = Substitute.For<IExcepcionEvaluadorUnicoRepository>();
        repoExcepciones.ObtenerPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns((AutorizacionExcepcionEvaluadorUnico?)null);

        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>())
            .Returns<Task<int>>(_ => throw new ExcepcionConflictoConcurrencia("Conflicto en BD."));
        var publicadorComite = Substitute.For<IPublicadorEventosComite>();

        var sut = CrearSut(
            repoComites: repoComites,
            repoAsignaciones: repoAsignaciones,
            repoExcepciones: repoExcepciones,
            publicadorEventosComite: publicadorComite,
            uow: uow);

        var comando = new AsignarEvaluadoresPostulacionCommand(
            comite.Id,
            postulacionId,
            _fechaLimite,
            UsuariosEvaluadoresIds: [eval1, eval2]);

        // Act
        var accion = () => sut.HandleAsync(comando, CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<ExcepcionConflictoConcurrencia>();
        await publicadorComite.DidNotReceiveWithAnyArgs().PublicarEvaluadoresAsignadosAsync(default!, default);
    }
}
