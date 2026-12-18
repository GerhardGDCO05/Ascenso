using Ascenso.Postulaciones.Application.Asignaciones.Comandos.AsignarEvaluadoresPostulacion;
using Ascenso.Postulaciones.Application.IntegracionEventos;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Application.Tests.Dobles;
using Ascenso.Postulaciones.Application.Tests.ObjectMothers;
using Ascenso.Postulaciones.Domain.Asignaciones.Entidades;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace Ascenso.Postulaciones.Application.Tests.RF39_ConflictosInteres;

// RF-39 / RF-06 (HU 39.1): Exclusión por conflicto de interés y cierre transaccional de alertas REEMPLAZO_PENDIENTE al asignar evaluadores.
public sealed class AsignarEvaluadoresConflictoCommandHandlerTests
{
    private static readonly DateTimeOffset _ahoraUtc = new(2026, 11, 25, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _fechaLimiteVigente = new(2026, 12, 10, 23, 59, 59, TimeSpan.Zero);

    private static AsignarEvaluadoresPostulacionCommandHandler CrearSut(
        IUsuarioActual? usuario = null,
        IComiteEvaluadorRepository? comiteRepo = null,
        IAsignacionEvaluacionRepository? asignacionRepo = null,
        IExcepcionEvaluadorUnicoRepository? excepcionRepo = null,
        IConflictoInteresRepository? conflictoRepo = null,
        IConsultaCodigoExpedientePostulacion? consultaCodigoExpediente = null,
        IPublicadorEventosComite? publicadorEventosComite = null,
        IUnitOfWork? uow = null)
        => new(
            usuario ?? ResultadoConsolidadoMother.UsuarioAutenticado(),
            comiteRepo ?? Substitute.For<IComiteEvaluadorRepository>(),
            asignacionRepo ?? CrearAsignacionRepoConCargaVacia(),
            excepcionRepo ?? CrearExcepcionRepoNula(),
            conflictoRepo ?? Substitute.For<IConflictoInteresRepository>(),
            consultaCodigoExpediente ?? Substitute.For<IConsultaCodigoExpedientePostulacion>(),
            publicadorEventosComite ?? Substitute.For<IPublicadorEventosComite>(),
            uow ?? Substitute.For<IUnitOfWork>(),
            new AsignarEvaluadoresPostulacionCommandValidator(),
            new FakeTimeProvider(_ahoraUtc));

    private static IAsignacionEvaluacionRepository CrearAsignacionRepoConCargaVacia()
    {
        var repo = Substitute.For<IAsignacionEvaluacionRepository>();
        repo.ObtenerCargaPorMiembroAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, int>());
        return repo;
    }

    private static IExcepcionEvaluadorUnicoRepository CrearExcepcionRepoNula()
    {
        var repo = Substitute.For<IExcepcionEvaluadorUnicoRepository>();
        repo.ObtenerPorPostulacionAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns((AutorizacionExcepcionEvaluadorUnico?)null);
        return repo;
    }

    // HU 39.1 (RF-39 / RN-POS-06): Asignación manual que incluye a un evaluador con conflicto declarado responde 422 EVALUADOR_CON_CONFLICTO_INTERES sin persistir.
    [Fact]
    public async Task AsignarManualmente_ConEvaluadorConConflicto_LanzaEvaluadorConConflictoYNoPersiste()
    {
        // Arrange (Stubs con evaluador conflictuado + Mocks de salida)
        var postulacionId = UuidV7.Nuevo();
        var evaluadorConConflicto = UuidV7.Nuevo();
        var evaluadorElegible = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            jefaturaUsuarioId: evaluadorConConflicto,
            evaluadoresAdicionalesIds: [evaluadorElegible]);

        var comiteRepo = Substitute.For<IComiteEvaluadorRepository>();
        comiteRepo.ObtenerPorIdAsync(comite.Id, Arg.Any<CancellationToken>()).Returns(comite);
        var asignacionRepo = CrearAsignacionRepoConCargaVacia();
        asignacionRepo.ListarVigentesPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>()).Returns([]);
        var conflictoRepo = Substitute.For<IConflictoInteresRepository>();
        conflictoRepo.ListarUsuariosConConflictoPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([evaluadorConConflicto]);
        conflictoRepo.ListarPendientesReemplazoPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([]);
        var uow = Substitute.For<IUnitOfWork>();

        var sut = CrearSut(
            comiteRepo: comiteRepo,
            asignacionRepo: asignacionRepo,
            conflictoRepo: conflictoRepo,
            uow: uow);

        var comando = new AsignarEvaluadoresPostulacionCommand(
            comite.Id,
            postulacionId,
            _fechaLimiteVigente,
            [evaluadorConConflicto, evaluadorElegible],
            CantidadEvaluadores: null);

        // Act
        var accion = () => sut.HandleAsync(comando, CancellationToken.None);

        // Assert
        var ex = (await accion.Should().ThrowAsync<EvaluadorConConflictoInteresException>()).Which;
        ex.Codigo.Should().Be("EVALUADOR_CON_CONFLICTO_INTERES");
        ex.EstadoHttp.Should().Be(422);
        await asignacionRepo.DidNotReceiveWithAnyArgs().AgregarRangoAsync(default!, default);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 39.1 (RF-39): Asignación manual que crea un reemplazo cierra el conflicto en REEMPLAZO_PENDIENTE más antiguo en la misma transacción.
    [Fact]
    public async Task AsignarManualmente_ConMultiplesConflictosPendientes_CierraSoloElMasAntiguoEnUnaTransaccion()
    {
        // Arrange (Stubs con 2 conflictos pendientes en fechas distintas + Mock de persistencia)
        var postulacionId = UuidV7.Nuevo();
        var evaluadorVigente = UuidV7.Nuevo();
        var evaluadorNuevo = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            jefaturaUsuarioId: evaluadorVigente,
            evaluadoresAdicionalesIds: [evaluadorNuevo]);
        var asignacionVigente = AsignacionEvaluacionMother.Pendiente(comite, evaluadorVigente, postulacionId);
        var conflictoReciente = ConflictoInteresMother.ReemplazoPendiente(
            postulacionId: postulacionId,
            convocatoriaId: comite.ConvocatoriaId,
            fechaDeclaracion: _ahoraUtc.AddHours(-1));
        var conflictoAntiguo = ConflictoInteresMother.ReemplazoPendiente(
            postulacionId: postulacionId,
            convocatoriaId: comite.ConvocatoriaId,
            fechaDeclaracion: _ahoraUtc.AddHours(-2));

        var comiteRepo = Substitute.For<IComiteEvaluadorRepository>();
        comiteRepo.ObtenerPorIdAsync(comite.Id, Arg.Any<CancellationToken>()).Returns(comite);
        var asignacionRepo = CrearAsignacionRepoConCargaVacia();
        asignacionRepo.ListarVigentesPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([asignacionVigente]);
        var conflictoRepo = Substitute.For<IConflictoInteresRepository>();
        conflictoRepo.ListarUsuariosConConflictoPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([]);
        conflictoRepo.ListarPendientesReemplazoPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([conflictoReciente, conflictoAntiguo]);
        var uow = Substitute.For<IUnitOfWork>();

        var sut = CrearSut(
            comiteRepo: comiteRepo,
            asignacionRepo: asignacionRepo,
            conflictoRepo: conflictoRepo,
            uow: uow);

        var comando = new AsignarEvaluadoresPostulacionCommand(
            comite.Id,
            postulacionId,
            _fechaLimiteVigente,
            [evaluadorNuevo],
            CantidadEvaluadores: null);

        // Act
        var dto = await sut.HandleAsync(comando, CancellationToken.None);

        // Assert
        dto.Asignaciones.Should().ContainSingle();
        conflictoAntiguo.EstadoSeguimiento.Should().Be(EstadoSeguimientoConflictoInteres.Reemplazado);
        conflictoAntiguo.AsignacionReemplazoId.Should().Be(dto.Asignaciones[0].Id);
        conflictoReciente.EstadoSeguimiento.Should().Be(EstadoSeguimientoConflictoInteres.ReemplazoPendiente);
        conflictoReciente.AsignacionReemplazoId.Should().BeNull();
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // HU 39.1 (RF-39): Asignación automática que crea un reemplazo cierra el conflicto pendiente en la misma transacción.
    [Fact]
    public async Task AsignarAutomaticamente_ConConflictoPendiente_CierraConflictoEnUnaTransaccion()
    {
        // Arrange (Stubs con 1 miembro libre y 1 conflicto pendiente + Mock de persistencia)
        var postulacionId = UuidV7.Nuevo();
        var evaluadorVigente = UuidV7.Nuevo();
        var evaluadorNuevo = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            jefaturaUsuarioId: evaluadorVigente,
            evaluadoresAdicionalesIds: [evaluadorNuevo]);
        var asignacionVigente = AsignacionEvaluacionMother.Pendiente(comite, evaluadorVigente, postulacionId);
        var conflictoPendiente = ConflictoInteresMother.ReemplazoPendiente(
            postulacionId: postulacionId,
            convocatoriaId: comite.ConvocatoriaId,
            fechaDeclaracion: _ahoraUtc.AddHours(-2));

        var comiteRepo = Substitute.For<IComiteEvaluadorRepository>();
        comiteRepo.ObtenerPorIdAsync(comite.Id, Arg.Any<CancellationToken>()).Returns(comite);
        var asignacionRepo = CrearAsignacionRepoConCargaVacia();
        asignacionRepo.ListarVigentesPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([asignacionVigente]);
        var conflictoRepo = Substitute.For<IConflictoInteresRepository>();
        conflictoRepo.ListarUsuariosConConflictoPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([]);
        conflictoRepo.ListarPendientesReemplazoPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([conflictoPendiente]);
        var uow = Substitute.For<IUnitOfWork>();

        var sut = CrearSut(
            comiteRepo: comiteRepo,
            asignacionRepo: asignacionRepo,
            conflictoRepo: conflictoRepo,
            uow: uow);

        var comando = new AsignarEvaluadoresPostulacionCommand(
            comite.Id,
            postulacionId,
            _fechaLimiteVigente,
            UsuariosEvaluadoresIds: null,
            CantidadEvaluadores: 1);

        // Act
        var dto = await sut.HandleAsync(comando, CancellationToken.None);

        // Assert
        dto.Asignaciones.Should().ContainSingle();
        conflictoPendiente.EstadoSeguimiento.Should().Be(EstadoSeguimientoConflictoInteres.Reemplazado);
        conflictoPendiente.AsignacionReemplazoId.Should().Be(dto.Asignaciones[0].Id);
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // HU 39.1 (RF-39): Cuando se crean más asignaciones nuevas que conflictos pendientes, cierra el único pendiente con la primera asignación.
    [Fact]
    public async Task AsignarManualmente_ConMasAsignacionesQueConflictosPendientes_CierraUnicoPendienteConPrimeraAsignacion()
    {
        // Arrange (Stubs con 2 nuevos evaluadores y 1 conflicto pendiente + Mock de persistencia)
        var postulacionId = UuidV7.Nuevo();
        var evaluadorNuevo1 = UuidV7.Nuevo();
        var evaluadorNuevo2 = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            jefaturaUsuarioId: evaluadorNuevo1,
            evaluadoresAdicionalesIds: [evaluadorNuevo2]);
        var unicoPendiente = ConflictoInteresMother.ReemplazoPendiente(
            postulacionId: postulacionId,
            convocatoriaId: comite.ConvocatoriaId,
            fechaDeclaracion: _ahoraUtc.AddHours(-2));

        var comiteRepo = Substitute.For<IComiteEvaluadorRepository>();
        comiteRepo.ObtenerPorIdAsync(comite.Id, Arg.Any<CancellationToken>()).Returns(comite);
        var asignacionRepo = CrearAsignacionRepoConCargaVacia();
        asignacionRepo.ListarVigentesPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([]);
        var conflictoRepo = Substitute.For<IConflictoInteresRepository>();
        conflictoRepo.ListarUsuariosConConflictoPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([]);
        conflictoRepo.ListarPendientesReemplazoPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([unicoPendiente]);
        var uow = Substitute.For<IUnitOfWork>();

        var sut = CrearSut(
            comiteRepo: comiteRepo,
            asignacionRepo: asignacionRepo,
            conflictoRepo: conflictoRepo,
            uow: uow);

        var comando = new AsignarEvaluadoresPostulacionCommand(
            comite.Id,
            postulacionId,
            _fechaLimiteVigente,
            [evaluadorNuevo1, evaluadorNuevo2],
            CantidadEvaluadores: null);

        // Act
        var dto = await sut.HandleAsync(comando, CancellationToken.None);

        // Assert
        dto.Asignaciones.Should().HaveCount(2);
        unicoPendiente.EstadoSeguimiento.Should().Be(EstadoSeguimientoConflictoInteres.Reemplazado);
        unicoPendiente.AsignacionReemplazoId.Should().Be(dto.Asignaciones[0].Id);
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // INT-05 / INT-16 (RF-06 / RF-39): Cuando existen conflictos pendientes de reemplazo, el evento agrupado se publica con motivo REASIGNACION_CONFLICTO.
    [Fact]
    public async Task AsignarEvaluadores_ConConflictosPendientesReemplazo_PublicaEventoConMotivoReasignacionConflicto()
    {
        // Arrange (Stubs con conflicto pendiente + Spy del publicador de comité)
        var postulacionId = UuidV7.Nuevo();
        var evaluadorNuevo1 = UuidV7.Nuevo();
        var evaluadorNuevo2 = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            jefaturaUsuarioId: evaluadorNuevo1,
            evaluadoresAdicionalesIds: [evaluadorNuevo2]);
        var conflictoPendiente = ConflictoInteresMother.ReemplazoPendiente(
            postulacionId: postulacionId,
            convocatoriaId: comite.ConvocatoriaId,
            fechaDeclaracion: _ahoraUtc.AddHours(-2));

        var comiteRepo = Substitute.For<IComiteEvaluadorRepository>();
        comiteRepo.ObtenerPorIdAsync(comite.Id, Arg.Any<CancellationToken>()).Returns(comite);
        var asignacionRepo = CrearAsignacionRepoConCargaVacia();
        asignacionRepo.ListarVigentesPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([]);
        var conflictoRepo = Substitute.For<IConflictoInteresRepository>();
        conflictoRepo.ListarUsuariosConConflictoPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([]);
        conflictoRepo.ListarPendientesReemplazoPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([conflictoPendiente]);
        var consultaCodigo = Substitute.For<IConsultaCodigoExpedientePostulacion>();
        consultaCodigo.ObtenerCodigoOAlternativoAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns("POST-2026-REASIG");

        EvaluadoresAsignadosAPostulacionPayload? payloadCapturado = null;
        var publicadorComite = Substitute.For<IPublicadorEventosComite>();
        publicadorComite.PublicarEvaluadoresAsignadosAsync(
                Arg.Do<EvaluadoresAsignadosAPostulacionPayload>(p => payloadCapturado = p),
                Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var sut = CrearSut(
            comiteRepo: comiteRepo,
            asignacionRepo: asignacionRepo,
            conflictoRepo: conflictoRepo,
            consultaCodigoExpediente: consultaCodigo,
            publicadorEventosComite: publicadorComite);

        var comando = new AsignarEvaluadoresPostulacionCommand(
            comite.Id,
            postulacionId,
            _fechaLimiteVigente,
            [evaluadorNuevo1, evaluadorNuevo2],
            CantidadEvaluadores: null);

        // Act
        var dto = await sut.HandleAsync(comando, CancellationToken.None);

        // Assert
        await publicadorComite.Received(1).PublicarEvaluadoresAsignadosAsync(
            Arg.Any<EvaluadoresAsignadosAPostulacionPayload>(),
            Arg.Any<CancellationToken>());
        payloadCapturado.Should().NotBeNull();
        payloadCapturado!.Motivo.Should().Be(EvaluadoresAsignadosAPostulacionPayload.MotivoReasignacionConflicto);
        payloadCapturado.Asignaciones.Should().HaveCount(2);
        payloadCapturado.Asignaciones.Select(a => a.AsignacionEvaluacionId)
            .Should().Equal(dto.Asignaciones.Select(a => a.Id));
        payloadCapturado.Asignaciones.Should().OnlyContain(a => a.CodigoExpediente == "POST-2026-REASIG");
    }
}
