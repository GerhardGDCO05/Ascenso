using System.Text.Json;
using Ascenso.Postulaciones.Application.Auditoria.Eventos;
using Ascenso.Postulaciones.Application.Auditoria.Interfaces;
using Ascenso.Postulaciones.Application.ConflictosInteres.Comandos.RegistrarConflictoInteres;
using Ascenso.Postulaciones.Application.Consolidacion.Comandos.ConsolidarPostulacion;
using Ascenso.Postulaciones.Application.Consolidacion.Interfaces;
using Ascenso.Postulaciones.Application.Consolidacion.Servicios;
using Ascenso.Postulaciones.Application.IntegracionEventos;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Application.Tests.Dobles;
using Ascenso.Postulaciones.Application.Tests.ObjectMothers;
using Ascenso.Postulaciones.Domain.Asignaciones.Agregados;
using Ascenso.Postulaciones.Domain.Asignaciones.Entidades;
using Ascenso.Postulaciones.Domain.Comites.Agregados;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.ConflictosInteres.Agregados;
using Ascenso.Postulaciones.Domain.Consolidacion.Agregados;
using Ascenso.Postulaciones.Domain.Consolidacion.ObjetosValor;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Evaluaciones.Agregados;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using FluentAssertions;
using FluentValidation;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Ascenso.Postulaciones.Application.Tests.RF39_ConflictosInteres;

// RF-39 (HU 39.1 y HU 39.2): Caso de uso RegistrarConflictoInteresCommandHandler — orquestación, reasignación, consolidación y auditoría RF-35.
public sealed class RegistrarConflictoInteresCommandHandlerTests
{
    private static readonly DateTimeOffset _ahoraUtc = new(2026, 11, 25, 15, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _fechaLimiteVigente = new(2026, 12, 10, 23, 59, 59, TimeSpan.Zero);

    private static RegistrarConflictoInteresCommandHandler CrearSut(
        IUsuarioActual? usuario = null,
        IPermisosUsuarioActual? permisos = null,
        IConflictoInteresRepository? conflictoRepo = null,
        IConsultaContextoConflictoInteresRepository? consultaContextoRepo = null,
        IAsignacionEvaluacionRepository? asignacionRepo = null,
        IConsultaAsignacionParaEvaluacionRepository? consultaAsignacionRepo = null,
        IEvaluacionRepository? evaluacionRepo = null,
        IComiteEvaluadorRepository? comiteRepo = null,
        IResultadoConsolidadoRepository? resultadoRepo = null,
        IConsolidadorPostulacionEvaluacion? consolidador = null,
        IPublicadorAuditoria? publicadorAuditoria = null,
        IRegistradorFalloAuditoria? registradorFallo = null,
        IConsultaCodigoExpedientePostulacion? consultaCodigoExpediente = null,
        IPublicadorEventosComite? publicadorEventosComite = null,
        IUnitOfWork? uow = null)
        => new(
            usuario ?? ResultadoConsolidadoMother.UsuarioAutenticado(),
            permisos ?? CrearPermisos(RegistrarConflictoInteresCommandHandler.PermisoEvaluacionesCalificar),
            conflictoRepo ?? CrearConflictoRepoSinPrevios(),
            consultaContextoRepo ?? Substitute.For<IConsultaContextoConflictoInteresRepository>(),
            asignacionRepo ?? CrearAsignacionRepoConCargaVacia(),
            consultaAsignacionRepo ?? Substitute.For<IConsultaAsignacionParaEvaluacionRepository>(),
            evaluacionRepo ?? Substitute.For<IEvaluacionRepository>(),
            comiteRepo ?? Substitute.For<IComiteEvaluadorRepository>(),
            resultadoRepo ?? Substitute.For<IResultadoConsolidadoRepository>(),
            consolidador ?? Substitute.For<IConsolidadorPostulacionEvaluacion>(),
            publicadorAuditoria ?? Substitute.For<IPublicadorAuditoria>(),
            registradorFallo ?? Substitute.For<IRegistradorFalloAuditoria>(),
            consultaCodigoExpediente ?? Substitute.For<IConsultaCodigoExpedientePostulacion>(),
            publicadorEventosComite ?? Substitute.For<IPublicadorEventosComite>(),
            uow ?? Substitute.For<IUnitOfWork>(),
            new RegistrarConflictoInteresCommandValidator(),
            new FakeTimeProvider(_ahoraUtc));

    private static IPermisosUsuarioActual CrearPermisos(params string[] permisosAsignados)
    {
        var permisos = Substitute.For<IPermisosUsuarioActual>();
        permisos.TienePermiso(Arg.Any<string>()).Returns(call => permisosAsignados.Contains(call.Arg<string>()));
        return permisos;
    }

    private static IConflictoInteresRepository CrearConflictoRepoSinPrevios()
    {
        var repo = Substitute.For<IConflictoInteresRepository>();
        repo.ExisteAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(false);
        repo.ListarUsuariosConConflictoPorPostulacionAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns([]);
        return repo;
    }

    private static IAsignacionEvaluacionRepository CrearAsignacionRepoConCargaVacia()
    {
        var repo = Substitute.For<IAsignacionEvaluacionRepository>();
        repo.ObtenerCargaPorMiembroAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, int>());
        return repo;
    }

    private static IConsultaContextoConflictoInteresRepository CrearContextoRepo(Guid postulacionId, Guid? convocatoriaId)
    {
        var repo = Substitute.For<IConsultaContextoConflictoInteresRepository>();
        repo.ObtenerConvocatoriaIdPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns(convocatoriaId);
        return repo;
    }

    private static ConsolidadorPostulacionEvaluacionAdapter CrearConsolidadorReal(
        Guid postulacionId,
        IUsuarioActual usuarioActual,
        IResultadoConsolidadoRepository resultadoRepo,
        IReadOnlyList<AsignacionEvaluacion> asignaciones,
        IReadOnlyList<Evaluacion> evaluaciones)
    {
        var consultaDatos = Substitute.For<IConsultaDatosConsolidacionRepository>();
        consultaDatos.ListarAsignacionesVigentesPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns(_ => asignaciones.Where(a => a.Estado != EstadoAsignacionEvaluacion.ReasignadaPorConflicto).ToArray());
        consultaDatos.ListarEvaluacionesDefinitivasPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns(_ => evaluaciones.Where(e => e.Estado == EstadoEvaluacion.EnviadaDefinitiva).ToArray());
        consultaDatos.ObtenerExcepcionEvaluadorUnicoPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns((AutorizacionExcepcionEvaluadorUnico?)null);

        var proveedorParametros = Substitute.For<IProveedorParametrosConsolidacion>();
        proveedorParametros.ObtenerParametrosAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(ParametrosConsolidacion.PorDefecto);

        var uowConsolidador = Substitute.For<IUnitOfWork>();
        uowConsolidador.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);

        var handlerConsolidacion = new ConsolidarPostulacionCommandHandler(
            usuarioActual,
            resultadoRepo,
            consultaDatos,
            proveedorParametros,
            uowConsolidador,
            new ConsolidarPostulacionCommandValidator(),
            new FakeTimeProvider(_ahoraUtc));

        return new ConsolidadorPostulacionEvaluacionAdapter(handlerConsolidacion);
    }

    // HU 39.1 (RF-39 / RN-POS-06): Evaluador con asignación PENDIENTE y suplente elegible persiste conflicto, reemplazo y emite evento de auditoría con todos sus campos.
    [Fact]
    public async Task RegistrarConflicto_EvaluadorConAsignacionPendienteYSuplente_PersisteReemplazoYPublicaAuditoriaCompleta()
    {
        // Arrange (Stubs de lectura + Mocks de salida para persistencia y auditoría)
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();
        var evaluadorC = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            convocatoriaId: convocatoriaId,
            jefaturaUsuarioId: evaluadorA,
            evaluadoresAdicionalesIds: [evaluadorB, evaluadorC]);
        var asignacionA = AsignacionEvaluacionMother.Pendiente(comite, evaluadorA, postulacionId, fechaLimite: _fechaLimiteVigente);
        var asignacionB = AsignacionEvaluacionMother.Pendiente(comite, evaluadorB, postulacionId, fechaLimite: _fechaLimiteVigente);

        var conflictoRepo = CrearConflictoRepoSinPrevios();
        var asignacionRepo = CrearAsignacionRepoConCargaVacia();
        asignacionRepo.ListarVigentesPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([asignacionA, asignacionB]);
        var consultaAsignacionRepo = Substitute.For<IConsultaAsignacionParaEvaluacionRepository>();
        consultaAsignacionRepo.ObtenerParaActualizarPorIdAsync(asignacionA.Id, Arg.Any<CancellationToken>())
            .Returns(asignacionA);
        var comiteRepo = Substitute.For<IComiteEvaluadorRepository>();
        comiteRepo.ObtenerPorIdAsync(comite.Id, Arg.Any<CancellationToken>()).Returns(comite);

        var publicador = Substitute.For<IPublicadorAuditoria>();
        var registradorFallo = Substitute.For<IRegistradorFalloAuditoria>();
        var uow = Substitute.For<IUnitOfWork>();

        var sut = CrearSut(
            usuario: ResultadoConsolidadoMother.UsuarioAutenticado(evaluadorA),
            conflictoRepo: conflictoRepo,
            consultaContextoRepo: CrearContextoRepo(postulacionId, convocatoriaId),
            asignacionRepo: asignacionRepo,
            consultaAsignacionRepo: consultaAsignacionRepo,
            comiteRepo: comiteRepo,
            publicadorAuditoria: publicador,
            registradorFallo: registradorFallo,
            uow: uow);

        var comando = new RegistrarConflictoInteresCommand(
            postulacionId,
            ConflictoInteresMother.MotivoValidoPorDefecto,
            IpOrigen: ConflictoInteresMother.IpOrigenPorDefecto);

        // Act
        var dto = await sut.HandleAsync(comando, CancellationToken.None);

        // Assert
        dto.PostulacionId.Should().Be(postulacionId);
        dto.ConvocatoriaId.Should().Be(convocatoriaId);
        dto.UsuarioDeclaranteId.Should().Be(evaluadorA);
        dto.RolDeclarante.Should().Be("EVALUADOR");
        dto.EstadoSeguimiento.Should().Be("REEMPLAZADO");
        dto.Irreversible.Should().BeTrue();
        dto.AsignacionReasignadaId.Should().Be(asignacionA.Id);
        dto.AsignacionReemplazoId.Should().NotBeNull();
        asignacionA.Estado.Should().Be(EstadoAsignacionEvaluacion.ReasignadaPorConflicto);

        await conflictoRepo.Received(1).AgregarAsync(
            Arg.Is<ConflictoInteres>(c => c.Id == dto.Id && c.IpOrigen == ConflictoInteresMother.IpOrigenPorDefecto),
            Arg.Any<CancellationToken>());
        await asignacionRepo.Received(1).AgregarRangoAsync(
            Arg.Is<IReadOnlyCollection<AsignacionEvaluacion>>(items =>
                items.Count == 1
                && items.Single().UsuarioEvaluadorId == evaluadorC
                && items.Single().Id == dto.AsignacionReemplazoId),
            Arg.Any<CancellationToken>());
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
        await publicador.Received(1).PublicarConflictoInteresRegistradoAsync(
            Arg.Is<EventoConflictoInteresRegistrado>(e =>
                e.Accion == EventoConflictoInteresRegistrado.NombreAccion
                && e.ConflictoInteresId == dto.Id
                && e.PostulacionId == postulacionId
                && e.ConvocatoriaId == convocatoriaId
                && e.UsuarioActorId == evaluadorA
                && e.RolDeclarante == "EVALUADOR"
                && e.MotivoJustificado == ConflictoInteresMother.MotivoValidoPorDefecto
                && e.IpOrigen == ConflictoInteresMother.IpOrigenPorDefecto
                && e.EstadoSeguimiento == "REEMPLAZADO"
                && e.AsignacionReasignadaId == asignacionA.Id
                && e.AsignacionReemplazoId == dto.AsignacionReemplazoId
                && e.FechaUtc == _ahoraUtc),
            Arg.Any<CancellationToken>());
        registradorFallo.ReceivedCalls().Should().BeEmpty();
    }

    // HU 39.1 (RF-39 / RN-POS-06): Evaluador con evaluación definitiva invalida su evaluación conservando puntaje 80.00 y crea reemplazo en una sola transacción.
    [Fact]
    public async Task RegistrarConflicto_EvaluadorConEvaluacionDefinitiva_InvalidaConservandoPuntaje80YReemplaza()
    {
        // Arrange (Stubs de lectura + Mocks de salida)
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();
        var evaluadorC = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            convocatoriaId: convocatoriaId,
            jefaturaUsuarioId: evaluadorA,
            evaluadoresAdicionalesIds: [evaluadorB, evaluadorC]);
        var asignacionA = AsignacionEvaluacionMother.EnProgreso(comite, evaluadorA, postulacionId, fechaLimite: _fechaLimiteVigente);
        var evaluacionA = EvaluacionMother.EnviadaDefinitiva(asignacionA, puntaje: 80.00m);
        asignacionA.CompletarEvaluacion(EvaluacionMother.FechaEvaluacionPorDefecto, evaluadorA);
        var asignacionB = AsignacionEvaluacionMother.Pendiente(comite, evaluadorB, postulacionId, fechaLimite: _fechaLimiteVigente);

        var asignacionRepo = CrearAsignacionRepoConCargaVacia();
        asignacionRepo.ListarVigentesPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([asignacionA, asignacionB]);
        var consultaAsignacionRepo = Substitute.For<IConsultaAsignacionParaEvaluacionRepository>();
        consultaAsignacionRepo.ObtenerParaActualizarPorIdAsync(asignacionA.Id, Arg.Any<CancellationToken>())
            .Returns(asignacionA);
        var evaluacionRepo = Substitute.For<IEvaluacionRepository>();
        evaluacionRepo.ObtenerParaActualizarPorAsignacionAsync(asignacionA.Id, Arg.Any<CancellationToken>())
            .Returns(evaluacionA);
        var comiteRepo = Substitute.For<IComiteEvaluadorRepository>();
        comiteRepo.ObtenerPorIdAsync(comite.Id, Arg.Any<CancellationToken>()).Returns(comite);
        var uow = Substitute.For<IUnitOfWork>();

        var sut = CrearSut(
            usuario: ResultadoConsolidadoMother.UsuarioAutenticado(evaluadorA),
            consultaContextoRepo: CrearContextoRepo(postulacionId, convocatoriaId),
            asignacionRepo: asignacionRepo,
            consultaAsignacionRepo: consultaAsignacionRepo,
            evaluacionRepo: evaluacionRepo,
            comiteRepo: comiteRepo,
            uow: uow);

        // Act
        var dto = await sut.HandleAsync(
            new RegistrarConflictoInteresCommand(postulacionId, ConflictoInteresMother.MotivoValidoPorDefecto),
            CancellationToken.None);

        // Assert
        dto.EstadoSeguimiento.Should().Be("REEMPLAZADO");
        asignacionA.Estado.Should().Be(EstadoAsignacionEvaluacion.ReasignadaPorConflicto);
        evaluacionA.Estado.Should().Be(EstadoEvaluacion.InvalidadaPorConflicto);
        evaluacionA.PuntajeTotalPonderado.Should().Be(80.00m);
        await asignacionRepo.Received(1).AgregarRangoAsync(
            Arg.Is<IReadOnlyCollection<AsignacionEvaluacion>>(items => items.Single().UsuarioEvaluadorId == evaluadorC),
            Arg.Any<CancellationToken>());
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // HU 39.1 (RF-39 / RN-POS-06): Sin candidato elegible en el comité persiste en REEMPLAZO_PENDIENTE sin crear nuevas asignaciones.
    [Fact]
    public async Task RegistrarConflicto_EvaluadorSinCandidatoElegible_PersisteReemplazoPendienteSinCrearAsignaciones()
    {
        // Arrange (Stubs con comité de solo 2 miembros ya asignados + Mocks de salida)
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            convocatoriaId: convocatoriaId,
            jefaturaUsuarioId: evaluadorA,
            evaluadoresAdicionalesIds: [evaluadorB]);
        var asignacionA = AsignacionEvaluacionMother.EnProgreso(comite, evaluadorA, postulacionId, fechaLimite: _fechaLimiteVigente);
        var evaluacionA = EvaluacionMother.EnviadaDefinitiva(asignacionA, puntaje: 80.00m);
        asignacionA.CompletarEvaluacion(EvaluacionMother.FechaEvaluacionPorDefecto, evaluadorA);
        var asignacionB = AsignacionEvaluacionMother.Pendiente(comite, evaluadorB, postulacionId, fechaLimite: _fechaLimiteVigente);

        var asignacionRepo = CrearAsignacionRepoConCargaVacia();
        asignacionRepo.ListarVigentesPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([asignacionA, asignacionB]);
        var consultaAsignacionRepo = Substitute.For<IConsultaAsignacionParaEvaluacionRepository>();
        consultaAsignacionRepo.ObtenerParaActualizarPorIdAsync(asignacionA.Id, Arg.Any<CancellationToken>())
            .Returns(asignacionA);
        var evaluacionRepo = Substitute.For<IEvaluacionRepository>();
        evaluacionRepo.ObtenerParaActualizarPorAsignacionAsync(asignacionA.Id, Arg.Any<CancellationToken>())
            .Returns(evaluacionA);
        var comiteRepo = Substitute.For<IComiteEvaluadorRepository>();
        comiteRepo.ObtenerPorIdAsync(comite.Id, Arg.Any<CancellationToken>()).Returns(comite);
        var uow = Substitute.For<IUnitOfWork>();

        var sut = CrearSut(
            usuario: ResultadoConsolidadoMother.UsuarioAutenticado(evaluadorA),
            consultaContextoRepo: CrearContextoRepo(postulacionId, convocatoriaId),
            asignacionRepo: asignacionRepo,
            consultaAsignacionRepo: consultaAsignacionRepo,
            evaluacionRepo: evaluacionRepo,
            comiteRepo: comiteRepo,
            uow: uow);

        // Act
        var dto = await sut.HandleAsync(
            new RegistrarConflictoInteresCommand(postulacionId, ConflictoInteresMother.MotivoValidoPorDefecto),
            CancellationToken.None);

        // Assert
        dto.EstadoSeguimiento.Should().Be("REEMPLAZO_PENDIENTE");
        dto.AsignacionReemplazoId.Should().BeNull();
        evaluacionA.Estado.Should().Be(EstadoEvaluacion.InvalidadaPorConflicto);
        evaluacionA.PuntajeTotalPonderado.Should().Be(80.00m);
        await asignacionRepo.DidNotReceiveWithAnyArgs().AgregarRangoAsync(default!, default);
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // HU 39.1 (RF-39 / RN-POS-06): Cuando el comité no existe persiste en REEMPLAZO_PENDIENTE sin abortar ni crear asignaciones.
    [Fact]
    public async Task RegistrarConflicto_EvaluadorSinComiteActivo_PersisteReemplazoPendienteSinAbortar()
    {
        // Arrange (Stub de comité retornando null + Mocks de salida)
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var evaluadorA = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(convocatoriaId: convocatoriaId, jefaturaUsuarioId: evaluadorA);
        var asignacionA = AsignacionEvaluacionMother.Pendiente(comite, evaluadorA, postulacionId, fechaLimite: _fechaLimiteVigente);

        var asignacionRepo = CrearAsignacionRepoConCargaVacia();
        asignacionRepo.ListarVigentesPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([asignacionA]);
        var consultaAsignacionRepo = Substitute.For<IConsultaAsignacionParaEvaluacionRepository>();
        consultaAsignacionRepo.ObtenerParaActualizarPorIdAsync(asignacionA.Id, Arg.Any<CancellationToken>())
            .Returns(asignacionA);
        var comiteRepo = Substitute.For<IComiteEvaluadorRepository>();
        comiteRepo.ObtenerPorIdAsync(comite.Id, Arg.Any<CancellationToken>()).Returns((ComiteEvaluador?)null);
        var uow = Substitute.For<IUnitOfWork>();

        var sut = CrearSut(
            usuario: ResultadoConsolidadoMother.UsuarioAutenticado(evaluadorA),
            consultaContextoRepo: CrearContextoRepo(postulacionId, convocatoriaId),
            asignacionRepo: asignacionRepo,
            consultaAsignacionRepo: consultaAsignacionRepo,
            comiteRepo: comiteRepo,
            uow: uow);

        // Act
        var dto = await sut.HandleAsync(
            new RegistrarConflictoInteresCommand(postulacionId, ConflictoInteresMother.MotivoValidoPorDefecto),
            CancellationToken.None);

        // Assert
        dto.EstadoSeguimiento.Should().Be("REEMPLAZO_PENDIENTE");
        dto.AsignacionReemplazoId.Should().BeNull();
        await asignacionRepo.DidNotReceiveWithAnyArgs().AgregarRangoAsync(default!, default);
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // HU 39.1 (RF-39): Un comando inválido falla en validación sin persistir ni publicar auditoría.
    [Fact]
    public async Task RegistrarConflicto_ConComandoInvalido_LanzaValidationExceptionYNoPersiste()
    {
        // Arrange (Mocks de salida)
        var conflictoRepo = CrearConflictoRepoSinPrevios();
        var uow = Substitute.For<IUnitOfWork>();
        var publicador = Substitute.For<IPublicadorAuditoria>();
        var sut = CrearSut(conflictoRepo: conflictoRepo, publicadorAuditoria: publicador, uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new RegistrarConflictoInteresCommand(UuidV7.Nuevo(), "corto"),
            CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<ValidationException>();
        await conflictoRepo.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
        await publicador.DidNotReceiveWithAnyArgs().PublicarConflictoInteresRegistradoAsync(default!, default);
    }

    // HU 39.1 (RF-39): Usuario no autenticado recibe NoAutenticadoException sin persistir.
    [Fact]
    public async Task RegistrarConflicto_SinUsuarioAutenticado_LanzaNoAutenticadoYNoPersiste()
    {
        // Arrange (Stub de usuario no autenticado + Mock de salida)
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(usuario: ResultadoConsolidadoMother.UsuarioNoAutenticado(), uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new RegistrarConflictoInteresCommand(UuidV7.Nuevo(), ConflictoInteresMother.MotivoValidoPorDefecto),
            CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<NoAutenticadoException>();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 39.1 (RF-39): Declaración duplicada del mismo usuario sobre la postulación lanza 409 CONFLICTO_INTERES_YA_DECLARADO sin persistir.
    [Fact]
    public async Task RegistrarConflicto_CuandoUsuarioYaDeclaroSobrePostulacion_LanzaYaDeclaradoYNoPersiste()
    {
        // Arrange (Stub indicando conflicto previo + Mocks de salida)
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var evaluadorId = UuidV7.Nuevo();
        var conflictoRepo = Substitute.For<IConflictoInteresRepository>();
        conflictoRepo.ExisteAsync(evaluadorId, postulacionId, Arg.Any<CancellationToken>()).Returns(true);
        var uow = Substitute.For<IUnitOfWork>();
        var publicador = Substitute.For<IPublicadorAuditoria>();
        var sut = CrearSut(
            usuario: ResultadoConsolidadoMother.UsuarioAutenticado(evaluadorId),
            conflictoRepo: conflictoRepo,
            consultaContextoRepo: CrearContextoRepo(postulacionId, convocatoriaId),
            publicadorAuditoria: publicador,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new RegistrarConflictoInteresCommand(postulacionId, ConflictoInteresMother.MotivoValidoPorDefecto),
            CancellationToken.None);

        // Assert
        var ex = (await accion.Should().ThrowAsync<ConflictoInteresYaDeclaradoException>()).Which;
        ex.Codigo.Should().Be(ConflictoInteresYaDeclaradoException.CodigoError);
        ex.EstadoHttp.Should().Be(409);
        await conflictoRepo.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
        await publicador.DidNotReceiveWithAnyArgs().PublicarConflictoInteresRegistradoAsync(default!, default);
    }

    // HU 39.1 (RF-39): Postulación sin contexto local lanza 404 POSTULACION_SIN_CONTEXTO_EVALUACION sin persistir.
    [Fact]
    public async Task RegistrarConflicto_CuandoPostulacionSinContexto_LanzaSinContextoEvaluacionYNoPersiste()
    {
        // Arrange (Stub de contexto retornando null + Mocks de salida)
        var postulacionId = UuidV7.Nuevo();
        var uow = Substitute.For<IUnitOfWork>();
        var publicador = Substitute.For<IPublicadorAuditoria>();
        var sut = CrearSut(
            consultaContextoRepo: CrearContextoRepo(postulacionId, convocatoriaId: null),
            publicadorAuditoria: publicador,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new RegistrarConflictoInteresCommand(postulacionId, ConflictoInteresMother.MotivoValidoPorDefecto),
            CancellationToken.None);

        // Assert
        var ex = (await accion.Should().ThrowAsync<PostulacionSinContextoEvaluacionException>()).Which;
        ex.Codigo.Should().Be(PostulacionSinContextoEvaluacionException.CodigoError);
        ex.EstadoHttp.Should().Be(404);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
        await publicador.DidNotReceiveWithAnyArgs().PublicarConflictoInteresRegistradoAsync(default!, default);
    }

    // HU 39.1 (RF-39): Evaluador sin asignación vigente en la postulación lanza 422 EVALUADOR_SIN_ASIGNACION_VIGENTE sin persistir.
    [Fact]
    public async Task RegistrarConflicto_EvaluadorSinAsignacionVigente_LanzaSinAsignacionVigenteYNoPersiste()
    {
        // Arrange (Stub con asignaciones de otro evaluador + Mocks de salida)
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var evaluadorSinAsignacion = UuidV7.Nuevo();
        var otroEvaluador = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(convocatoriaId: convocatoriaId, jefaturaUsuarioId: otroEvaluador);
        var asignacionOtro = AsignacionEvaluacionMother.Pendiente(comite, otroEvaluador, postulacionId);

        var asignacionRepo = CrearAsignacionRepoConCargaVacia();
        asignacionRepo.ListarVigentesPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([asignacionOtro]);
        var uow = Substitute.For<IUnitOfWork>();
        var publicador = Substitute.For<IPublicadorAuditoria>();

        var sut = CrearSut(
            usuario: ResultadoConsolidadoMother.UsuarioAutenticado(evaluadorSinAsignacion),
            consultaContextoRepo: CrearContextoRepo(postulacionId, convocatoriaId),
            asignacionRepo: asignacionRepo,
            publicadorAuditoria: publicador,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new RegistrarConflictoInteresCommand(postulacionId, ConflictoInteresMother.MotivoValidoPorDefecto),
            CancellationToken.None);

        // Assert
        var ex = (await accion.Should().ThrowAsync<EvaluadorSinAsignacionVigenteException>()).Which;
        ex.Codigo.Should().Be(EvaluadorSinAsignacionVigenteException.CodigoError);
        ex.EstadoHttp.Should().Be(422);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
        await publicador.DidNotReceiveWithAnyArgs().PublicarConflictoInteresRegistradoAsync(default!, default);
    }

    // HU 39.1 (RF-39): Si ObtenerParaActualizarPorIdAsync retorna null para la asignación vigente, lanza 422 EVALUADOR_SIN_ASIGNACION_VIGENTE sin persistir.
    [Fact]
    public async Task RegistrarConflicto_CuandoAsignacionNoExisteParaActualizar_LanzaSinAsignacionVigenteYNoPersiste()
    {
        // Arrange (Stub de lectura con asignación + Stub de actualización retornando null + Mocks de salida)
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var evaluadorA = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(convocatoriaId: convocatoriaId, jefaturaUsuarioId: evaluadorA);
        var asignacionA = AsignacionEvaluacionMother.Pendiente(comite, evaluadorA, postulacionId);

        var asignacionRepo = CrearAsignacionRepoConCargaVacia();
        asignacionRepo.ListarVigentesPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([asignacionA]);
        var consultaAsignacionRepo = Substitute.For<IConsultaAsignacionParaEvaluacionRepository>();
        consultaAsignacionRepo.ObtenerParaActualizarPorIdAsync(asignacionA.Id, Arg.Any<CancellationToken>())
            .Returns((AsignacionEvaluacion?)null);
        var uow = Substitute.For<IUnitOfWork>();
        var publicador = Substitute.For<IPublicadorAuditoria>();

        var sut = CrearSut(
            usuario: ResultadoConsolidadoMother.UsuarioAutenticado(evaluadorA),
            consultaContextoRepo: CrearContextoRepo(postulacionId, convocatoriaId),
            asignacionRepo: asignacionRepo,
            consultaAsignacionRepo: consultaAsignacionRepo,
            publicadorAuditoria: publicador,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new RegistrarConflictoInteresCommand(postulacionId, ConflictoInteresMother.MotivoValidoPorDefecto),
            CancellationToken.None);

        // Assert
        var ex = (await accion.Should().ThrowAsync<EvaluadorSinAsignacionVigenteException>()).Which;
        ex.Codigo.Should().Be(EvaluadorSinAsignacionVigenteException.CodigoError);
        ex.EstadoHttp.Should().Be(422);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
        await publicador.DidNotReceiveWithAnyArgs().PublicarConflictoInteresRegistradoAsync(default!, default);
    }

    // HU 39.1 (RF-39 / HU 37.1): Usuario con evaluaciones:calificar y comites:gestionar sin indicar rolDeclarante recibe 422 ROL_DECLARANTE_REQUERIDO sin persistir.
    [Fact]
    public async Task RegistrarConflicto_UsuarioConAmbosPermisosSinIndicarRol_LanzaRolRequeridoYNoPersiste()
    {
        // Arrange (Stub con permisos duales + Mock de salida)
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            permisos: CrearPermisos(
                RegistrarConflictoInteresCommandHandler.PermisoEvaluacionesCalificar,
                RegistrarConflictoInteresCommandHandler.PermisoComitesGestionar),
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new RegistrarConflictoInteresCommand(UuidV7.Nuevo(), ConflictoInteresMother.MotivoValidoPorDefecto, RolDeclaranteSolicitado: null),
            CancellationToken.None);

        // Assert
        var ex = (await accion.Should().ThrowAsync<RolDeclaranteRequeridoException>()).Which;
        ex.Codigo.Should().Be(RolDeclaranteRequeridoException.CodigoError);
        ex.EstadoHttp.Should().Be(422);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 39.1 (RF-39 / HU 37.1): Usuario que solicita un rol para el cual no posee permiso recibe 403 ROL_DECLARANTE_NO_AUTORIZADO sin persistir.
    [Fact]
    public async Task RegistrarConflicto_UsuarioSolicitaRolSinPermisoCorrespondiente_LanzaRolNoAutorizadoYNoPersiste()
    {
        // Arrange (Stub solo con evaluaciones:calificar + Mock de salida)
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            permisos: CrearPermisos(RegistrarConflictoInteresCommandHandler.PermisoEvaluacionesCalificar),
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new RegistrarConflictoInteresCommand(
                UuidV7.Nuevo(),
                ConflictoInteresMother.MotivoValidoPorDefecto,
                RolDeclaranteSolicitado: RolConflicto.Coordinador),
            CancellationToken.None);

        // Assert
        var ex = (await accion.Should().ThrowAsync<RolDeclaranteNoAutorizadoException>()).Which;
        ex.Codigo.Should().Be(RolDeclaranteNoAutorizadoException.CodigoError);
        ex.EstadoHttp.Should().Be(403);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 39.1 y HU 39.2 (RF-39 / HU 37.1): Usuario sin evaluaciones:calificar ni comites:gestionar (incluidos conflictos_interes:gestionar o evaluaciones:registrar_propia) recibe 403 ROL_DECLARANTE_NO_AUTORIZADO sin persistir.
    [Theory]
    [InlineData]
    [InlineData("conflictos_interes:gestionar")]
    [InlineData("evaluaciones:registrar_propia")]
    public async Task RegistrarConflicto_SinPermisosDeclarantes_LanzaRolNoAutorizadoYNoPersiste(params string[] permisosUsuario)
    {
        // Arrange (Stub sin permisos habilitantes + Mock de salida)
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            permisos: CrearPermisos(permisosUsuario),
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new RegistrarConflictoInteresCommand(UuidV7.Nuevo(), ConflictoInteresMother.MotivoValidoPorDefecto),
            CancellationToken.None);

        // Assert
        var ex = (await accion.Should().ThrowAsync<RolDeclaranteNoAutorizadoException>()).Which;
        ex.Codigo.Should().Be(RolDeclaranteNoAutorizadoException.CodigoError);
        ex.EstadoHttp.Should().Be(403);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 39.1 (RF-39 / HU 37.1): Usuario con ambos permisos que indica EVALUADOR aplica el flujo de evaluador con reemplazo.
    [Fact]
    public async Task RegistrarConflicto_UsuarioConAmbosPermisosIndicandoEvaluador_AplicaFlujoEvaluadorYReemplaza()
    {
        // Arrange (Stubs con usuario dual y suplente disponible + Mocks de salida)
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var usuarioDual = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();
        var evaluadorC = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            convocatoriaId: convocatoriaId,
            jefaturaUsuarioId: usuarioDual,
            evaluadoresAdicionalesIds: [evaluadorB, evaluadorC]);
        var asignacionDual = AsignacionEvaluacionMother.Pendiente(comite, usuarioDual, postulacionId, fechaLimite: _fechaLimiteVigente);
        var asignacionB = AsignacionEvaluacionMother.Pendiente(comite, evaluadorB, postulacionId, fechaLimite: _fechaLimiteVigente);

        var asignacionRepo = CrearAsignacionRepoConCargaVacia();
        asignacionRepo.ListarVigentesPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([asignacionDual, asignacionB]);
        var consultaAsignacionRepo = Substitute.For<IConsultaAsignacionParaEvaluacionRepository>();
        consultaAsignacionRepo.ObtenerParaActualizarPorIdAsync(asignacionDual.Id, Arg.Any<CancellationToken>())
            .Returns(asignacionDual);
        var comiteRepo = Substitute.For<IComiteEvaluadorRepository>();
        comiteRepo.ObtenerPorIdAsync(comite.Id, Arg.Any<CancellationToken>()).Returns(comite);
        var uow = Substitute.For<IUnitOfWork>();

        var sut = CrearSut(
            usuario: ResultadoConsolidadoMother.UsuarioAutenticado(usuarioDual),
            permisos: CrearPermisos(
                RegistrarConflictoInteresCommandHandler.PermisoEvaluacionesCalificar,
                RegistrarConflictoInteresCommandHandler.PermisoComitesGestionar),
            consultaContextoRepo: CrearContextoRepo(postulacionId, convocatoriaId),
            asignacionRepo: asignacionRepo,
            consultaAsignacionRepo: consultaAsignacionRepo,
            comiteRepo: comiteRepo,
            uow: uow);

        // Act
        var dto = await sut.HandleAsync(
            new RegistrarConflictoInteresCommand(postulacionId, ConflictoInteresMother.MotivoValidoPorDefecto, RolConflicto.Evaluador),
            CancellationToken.None);

        // Assert
        dto.RolDeclarante.Should().Be("EVALUADOR");
        dto.EstadoSeguimiento.Should().Be("REEMPLAZADO");
        await asignacionRepo.Received(1).AgregarRangoAsync(
            Arg.Is<IReadOnlyCollection<AsignacionEvaluacion>>(items => items.Single().UsuarioEvaluadorId == evaluadorC),
            Arg.Any<CancellationToken>());
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // HU 39.1 (RF-39 / RF-09): Ranking CONFIRMADO bloquea la declaración del evaluador con 409 CONSOLIDACION_CERRADA sin tocar asignación ni evaluación.
    [Fact]
    public async Task RegistrarConflicto_EvaluadorConRankingConfirmado_LanzaConsolidacionCerradaYNoPersiste()
    {
        // Arrange (Stub de resultado confirmado + Mocks de salida)
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var evaluadorA = UuidV7.Nuevo();
        var resultadoConfirmado = ResultadoConsolidadoMother.Confirmado(convocatoriaId, postulacionId);
        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        resultadoRepo.ObtenerParaActualizarPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns(resultadoConfirmado);
        var uow = Substitute.For<IUnitOfWork>();
        var publicador = Substitute.For<IPublicadorAuditoria>();

        var sut = CrearSut(
            usuario: ResultadoConsolidadoMother.UsuarioAutenticado(evaluadorA),
            consultaContextoRepo: CrearContextoRepo(postulacionId, convocatoriaId),
            resultadoRepo: resultadoRepo,
            publicadorAuditoria: publicador,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new RegistrarConflictoInteresCommand(postulacionId, ConflictoInteresMother.MotivoValidoPorDefecto),
            CancellationToken.None);

        // Assert
        var ex = (await accion.Should().ThrowAsync<ConsolidacionCerradaException>()).Which;
        ex.Codigo.Should().Be(ConsolidacionCerradaException.CodigoError);
        ex.EstadoHttp.Should().Be(409);
        resultadoRepo.DidNotReceiveWithAnyArgs().Eliminar(default!);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
        await publicador.DidNotReceiveWithAnyArgs().PublicarConflictoInteresRegistradoAsync(default!, default);
    }

    // HU 39.1 (RF-39 / RF-10): Consolidación provisional con decisión formal de caso límite bloquea al evaluador con 409 CONSOLIDACION_CERRADA.
    [Fact]
    public async Task RegistrarConflicto_EvaluadorConProvisionalYCasoLimite_LanzaConsolidacionCerradaYNoPersiste()
    {
        // Arrange (Stub de resultado provisional con caso límite + Mocks de salida)
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var resultadoConCasoLimite = ResultadoConsolidadoMother.ProvisionalConCasoLimite(convocatoriaId, postulacionId);
        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        resultadoRepo.ObtenerParaActualizarPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns(resultadoConCasoLimite);
        var uow = Substitute.For<IUnitOfWork>();

        var sut = CrearSut(
            consultaContextoRepo: CrearContextoRepo(postulacionId, convocatoriaId),
            resultadoRepo: resultadoRepo,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new RegistrarConflictoInteresCommand(postulacionId, ConflictoInteresMother.MotivoValidoPorDefecto),
            CancellationToken.None);

        // Assert
        var ex = (await accion.Should().ThrowAsync<ConsolidacionCerradaException>()).Which;
        ex.Codigo.Should().Be(ConsolidacionCerradaException.CodigoError);
        ex.EstadoHttp.Should().Be(409);
        resultadoRepo.DidNotReceiveWithAnyArgs().Eliminar(default!);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 39.1 (RF-39 / RF-09): Ranking PROVISIONAL sin caso límite se elimina en la misma transacción y dispara recálculo tras el commit.
    [Fact]
    public async Task RegistrarConflicto_EvaluadorConRankingProvisional_EliminaProvisionalYRecalculaTrasCommit()
    {
        // Arrange (Stubs + Mocks de salida con registro de secuencia de efectos salientes)
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();
        var evaluadorC = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            convocatoriaId: convocatoriaId,
            jefaturaUsuarioId: evaluadorA,
            evaluadoresAdicionalesIds: [evaluadorB, evaluadorC]);
        var asignacionA = AsignacionEvaluacionMother.EnProgreso(comite, evaluadorA, postulacionId, fechaLimite: _fechaLimiteVigente);
        var evaluacionA = EvaluacionMother.EnviadaDefinitiva(asignacionA, puntaje: 80.00m);
        asignacionA.CompletarEvaluacion(EvaluacionMother.FechaEvaluacionPorDefecto, evaluadorA);
        var asignacionB = AsignacionEvaluacionMother.EnProgreso(comite, evaluadorB, postulacionId, fechaLimite: _fechaLimiteVigente);
        asignacionB.CompletarEvaluacion(EvaluacionMother.FechaEvaluacionPorDefecto, evaluadorB);
        var provisional = ResultadoConsolidadoMother.Provisional(convocatoriaId, postulacionId, puntajeConsolidado: 85.00m);

        var secuencia = new List<string>();
        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        resultadoRepo.ObtenerParaActualizarPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns(provisional);
        resultadoRepo.When(r => r.Eliminar(provisional)).Do(_ => secuencia.Add("Eliminar"));

        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                secuencia.Add("GuardarCambios");
                return Task.FromResult(1);
            });

        var consolidador = Substitute.For<IConsolidadorPostulacionEvaluacion>();
        consolidador.IntentarConsolidarAutomaticamenteAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                secuencia.Add("IntentarConsolidar");
                return Task.CompletedTask;
            });

        var asignacionRepo = CrearAsignacionRepoConCargaVacia();
        asignacionRepo.ListarVigentesPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([asignacionA, asignacionB]);
        var consultaAsignacionRepo = Substitute.For<IConsultaAsignacionParaEvaluacionRepository>();
        consultaAsignacionRepo.ObtenerParaActualizarPorIdAsync(asignacionA.Id, Arg.Any<CancellationToken>())
            .Returns(asignacionA);
        var evaluacionRepo = Substitute.For<IEvaluacionRepository>();
        evaluacionRepo.ObtenerParaActualizarPorAsignacionAsync(asignacionA.Id, Arg.Any<CancellationToken>())
            .Returns(evaluacionA);
        var comiteRepo = Substitute.For<IComiteEvaluadorRepository>();
        comiteRepo.ObtenerPorIdAsync(comite.Id, Arg.Any<CancellationToken>()).Returns(comite);

        var sut = CrearSut(
            usuario: ResultadoConsolidadoMother.UsuarioAutenticado(evaluadorA),
            consultaContextoRepo: CrearContextoRepo(postulacionId, convocatoriaId),
            asignacionRepo: asignacionRepo,
            consultaAsignacionRepo: consultaAsignacionRepo,
            evaluacionRepo: evaluacionRepo,
            comiteRepo: comiteRepo,
            resultadoRepo: resultadoRepo,
            consolidador: consolidador,
            uow: uow);

        // Act
        var dto = await sut.HandleAsync(
            new RegistrarConflictoInteresCommand(postulacionId, ConflictoInteresMother.MotivoValidoPorDefecto),
            CancellationToken.None);

        // Assert
        dto.EstadoSeguimiento.Should().Be("REEMPLAZADO");
        resultadoRepo.Received(1).Eliminar(provisional);
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
        await consolidador.Received(1).IntentarConsolidarAutomaticamenteAsync(postulacionId, Arg.Any<CancellationToken>());
        secuencia.Should().ContainInOrder("Eliminar", "GuardarCambios", "IntentarConsolidar");
    }

    // HU 39.1 (RF-39 / RF-09): Con consolidador real, si quedan menos de 2 definitivas no deja un resultado provisional obsoleto.
    [Fact]
    public async Task RegistrarConflicto_ConConsolidadorRealYMenosDeDosDefinitivas_NoDejaProvisionalObsoleto()
    {
        // Arrange (Consolidador real + estado en memoria para el resultado consolidado)
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            convocatoriaId: convocatoriaId,
            jefaturaUsuarioId: evaluadorA,
            evaluadoresAdicionalesIds: [evaluadorB]);
        var asignacionA = AsignacionEvaluacionMother.EnProgreso(comite, evaluadorA, postulacionId, fechaLimite: _fechaLimiteVigente);
        var evaluacionA = EvaluacionMother.EnviadaDefinitiva(asignacionA, puntaje: 80.00m);
        asignacionA.CompletarEvaluacion(EvaluacionMother.FechaEvaluacionPorDefecto, evaluadorA);
        var asignacionB = AsignacionEvaluacionMother.EnProgreso(comite, evaluadorB, postulacionId, fechaLimite: _fechaLimiteVigente);
        var evaluacionB = EvaluacionMother.EnviadaDefinitiva(asignacionB, puntaje: 90.00m);
        asignacionB.CompletarEvaluacion(EvaluacionMother.FechaEvaluacionPorDefecto, evaluadorB);

        ResultadoConsolidadoRanking? resultadoActual = ResultadoConsolidadoMother.Provisional(
            convocatoriaId,
            postulacionId,
            puntajeConsolidado: 85.00m,
            cantidadEvaluacionesValidas: 2);

        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        resultadoRepo.ObtenerParaActualizarPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns(_ => resultadoActual);
        resultadoRepo.When(r => r.Eliminar(Arg.Any<ResultadoConsolidadoRanking>()))
            .Do(_ => resultadoActual = null);
        resultadoRepo.AgregarAsync(Arg.Do<ResultadoConsolidadoRanking>(nuevo => resultadoActual = nuevo), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var usuario = ResultadoConsolidadoMother.UsuarioAutenticado(evaluadorA);
        var consolidadorReal = CrearConsolidadorReal(
            postulacionId,
            usuario,
            resultadoRepo,
            [asignacionA, asignacionB],
            [evaluacionA, evaluacionB]);

        var asignacionRepo = CrearAsignacionRepoConCargaVacia();
        asignacionRepo.ListarVigentesPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([asignacionA, asignacionB]);
        var consultaAsignacionRepo = Substitute.For<IConsultaAsignacionParaEvaluacionRepository>();
        consultaAsignacionRepo.ObtenerParaActualizarPorIdAsync(asignacionA.Id, Arg.Any<CancellationToken>())
            .Returns(asignacionA);
        var evaluacionRepo = Substitute.For<IEvaluacionRepository>();
        evaluacionRepo.ObtenerParaActualizarPorAsignacionAsync(asignacionA.Id, Arg.Any<CancellationToken>())
            .Returns(evaluacionA);
        var comiteRepo = Substitute.For<IComiteEvaluadorRepository>();
        comiteRepo.ObtenerPorIdAsync(comite.Id, Arg.Any<CancellationToken>()).Returns(comite);

        var sut = CrearSut(
            usuario: usuario,
            consultaContextoRepo: CrearContextoRepo(postulacionId, convocatoriaId),
            asignacionRepo: asignacionRepo,
            consultaAsignacionRepo: consultaAsignacionRepo,
            evaluacionRepo: evaluacionRepo,
            comiteRepo: comiteRepo,
            resultadoRepo: resultadoRepo,
            consolidador: consolidadorReal);

        // Act
        var dto = await sut.HandleAsync(
            new RegistrarConflictoInteresCommand(postulacionId, ConflictoInteresMother.MotivoValidoPorDefecto),
            CancellationToken.None);

        // Assert
        dto.EstadoSeguimiento.Should().Be("REEMPLAZO_PENDIENTE");
        resultadoActual.Should().BeNull();
    }

    // HU 39.1 (RF-39 / RF-09): Con consolidador real y dos evaluaciones definitivas restantes sin pendientes, recalcula provisional limpio (85.00).
    [Fact]
    public async Task RegistrarConflicto_ConConsolidadorRealYDosDefinitivasRestantes_RecreaProvisionalConPromedio85()
    {
        // Arrange (Consolidador real con 3 evaluadores completados)
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();
        var evaluadorC = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            convocatoriaId: convocatoriaId,
            jefaturaUsuarioId: evaluadorA,
            evaluadoresAdicionalesIds: [evaluadorB, evaluadorC]);
        var asignacionA = AsignacionEvaluacionMother.EnProgreso(comite, evaluadorA, postulacionId, fechaLimite: _fechaLimiteVigente);
        var evaluacionA = EvaluacionMother.EnviadaDefinitiva(asignacionA, puntaje: 60.00m);
        asignacionA.CompletarEvaluacion(EvaluacionMother.FechaEvaluacionPorDefecto, evaluadorA);
        var asignacionB = AsignacionEvaluacionMother.EnProgreso(comite, evaluadorB, postulacionId, fechaLimite: _fechaLimiteVigente);
        var evaluacionB = EvaluacionMother.EnviadaDefinitiva(asignacionB, puntaje: 90.00m);
        asignacionB.CompletarEvaluacion(EvaluacionMother.FechaEvaluacionPorDefecto, evaluadorB);
        var asignacionC = AsignacionEvaluacionMother.EnProgreso(comite, evaluadorC, postulacionId, fechaLimite: _fechaLimiteVigente);
        var evaluacionC = EvaluacionMother.EnviadaDefinitiva(asignacionC, puntaje: 80.00m);
        asignacionC.CompletarEvaluacion(EvaluacionMother.FechaEvaluacionPorDefecto, evaluadorC);

        var resultadoInicial = ResultadoConsolidadoMother.Provisional(
            convocatoriaId,
            postulacionId,
            puntajeConsolidado: 76.67m,
            cantidadEvaluacionesValidas: 3);
        ResultadoConsolidadoRanking? resultadoActual = resultadoInicial;

        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        resultadoRepo.ObtenerParaActualizarPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns(_ => resultadoActual);
        resultadoRepo.When(r => r.Eliminar(Arg.Any<ResultadoConsolidadoRanking>()))
            .Do(_ => resultadoActual = null);
        resultadoRepo.AgregarAsync(Arg.Do<ResultadoConsolidadoRanking>(nuevo => resultadoActual = nuevo), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var usuario = ResultadoConsolidadoMother.UsuarioAutenticado(evaluadorA);
        var consolidadorReal = CrearConsolidadorReal(
            postulacionId,
            usuario,
            resultadoRepo,
            [asignacionA, asignacionB, asignacionC],
            [evaluacionA, evaluacionB, evaluacionC]);

        var asignacionRepo = CrearAsignacionRepoConCargaVacia();
        asignacionRepo.ListarVigentesPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([asignacionA, asignacionB, asignacionC]);
        var consultaAsignacionRepo = Substitute.For<IConsultaAsignacionParaEvaluacionRepository>();
        consultaAsignacionRepo.ObtenerParaActualizarPorIdAsync(asignacionA.Id, Arg.Any<CancellationToken>())
            .Returns(asignacionA);
        var evaluacionRepo = Substitute.For<IEvaluacionRepository>();
        evaluacionRepo.ObtenerParaActualizarPorAsignacionAsync(asignacionA.Id, Arg.Any<CancellationToken>())
            .Returns(evaluacionA);
        var comiteRepo = Substitute.For<IComiteEvaluadorRepository>();
        comiteRepo.ObtenerPorIdAsync(comite.Id, Arg.Any<CancellationToken>()).Returns(comite);

        var sut = CrearSut(
            usuario: usuario,
            consultaContextoRepo: CrearContextoRepo(postulacionId, convocatoriaId),
            asignacionRepo: asignacionRepo,
            consultaAsignacionRepo: consultaAsignacionRepo,
            evaluacionRepo: evaluacionRepo,
            comiteRepo: comiteRepo,
            resultadoRepo: resultadoRepo,
            consolidador: consolidadorReal);

        // Act
        var dto = await sut.HandleAsync(
            new RegistrarConflictoInteresCommand(postulacionId, ConflictoInteresMother.MotivoValidoPorDefecto),
            CancellationToken.None);

        // Assert
        dto.EstadoSeguimiento.Should().Be("REEMPLAZO_PENDIENTE");
        resultadoActual.Should().NotBeNull();
        resultadoActual!.Id.Should().NotBe(resultadoInicial.Id);
        resultadoActual.EstadoConfirmacionRanking.Should().Be(EstadoRanking.Provisional);
        resultadoActual.PuntajeConsolidado.Should().Be(85.00m);
        resultadoActual.CantidadEvaluacionesValidas.Should().Be(2);
    }

    // HU 39.1 (RF-39): Si GuardarCambiosAsync lanza AsignacionDuplicadaException al persistir un reemplazo, traduce a 409 CONFLICTO_CONCURRENCIA.
    [Fact]
    public async Task RegistrarConflicto_CuandoReemplazoChocaConAsignacionDuplicada_TraduceAConflictoConcurrencia()
    {
        // Arrange (Stubs con suplente disponible + UnitOfWork fallando con AsignacionDuplicadaException)
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();
        var evaluadorC = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            convocatoriaId: convocatoriaId,
            jefaturaUsuarioId: evaluadorA,
            evaluadoresAdicionalesIds: [evaluadorB, evaluadorC]);
        var asignacionA = AsignacionEvaluacionMother.Pendiente(comite, evaluadorA, postulacionId, fechaLimite: _fechaLimiteVigente);
        var asignacionB = AsignacionEvaluacionMother.Pendiente(comite, evaluadorB, postulacionId, fechaLimite: _fechaLimiteVigente);

        var asignacionRepo = CrearAsignacionRepoConCargaVacia();
        asignacionRepo.ListarVigentesPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([asignacionA, asignacionB]);
        var consultaAsignacionRepo = Substitute.For<IConsultaAsignacionParaEvaluacionRepository>();
        consultaAsignacionRepo.ObtenerParaActualizarPorIdAsync(asignacionA.Id, Arg.Any<CancellationToken>())
            .Returns(asignacionA);
        var comiteRepo = Substitute.For<IComiteEvaluadorRepository>();
        comiteRepo.ObtenerPorIdAsync(comite.Id, Arg.Any<CancellationToken>()).Returns(comite);
        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new AsignacionDuplicadaException());
        var publicador = Substitute.For<IPublicadorAuditoria>();

        var sut = CrearSut(
            usuario: ResultadoConsolidadoMother.UsuarioAutenticado(evaluadorA),
            consultaContextoRepo: CrearContextoRepo(postulacionId, convocatoriaId),
            asignacionRepo: asignacionRepo,
            consultaAsignacionRepo: consultaAsignacionRepo,
            comiteRepo: comiteRepo,
            publicadorAuditoria: publicador,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new RegistrarConflictoInteresCommand(postulacionId, ConflictoInteresMother.MotivoValidoPorDefecto),
            CancellationToken.None);

        // Assert
        var ex = (await accion.Should().ThrowAsync<ExcepcionConflictoConcurrencia>()).Which;
        ex.Codigo.Should().Be(ExcepcionConflictoConcurrencia.CodigoError);
        ex.EstadoHttp.Should().Be(409);
        await publicador.DidNotReceiveWithAnyArgs().PublicarConflictoInteresRegistradoAsync(default!, default);
    }

    // HU 39.2 (RF-39 / RN-POS-06): Coordinador registra conflicto en DELEGACION_PENDIENTE sin alterar asignaciones ni consolidación y publica auditoría.
    [Fact]
    public async Task RegistrarConflicto_DeCoordinador_PersisteDelegacionPendienteSinTocarAsignacionesYPublicaAuditoria()
    {
        // Arrange (Stubs de coordinador + Mocks de salida y Dummies de evaluación)
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var conflictoRepo = CrearConflictoRepoSinPrevios();
        var asignacionRepo = Substitute.For<IAsignacionEvaluacionRepository>();
        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        var consolidador = Substitute.For<IConsolidadorPostulacionEvaluacion>();
        var publicador = Substitute.For<IPublicadorAuditoria>();
        var uow = Substitute.For<IUnitOfWork>();

        var sut = CrearSut(
            usuario: ResultadoConsolidadoMother.UsuarioAutenticado(coordinadorId),
            permisos: CrearPermisos(RegistrarConflictoInteresCommandHandler.PermisoComitesGestionar),
            conflictoRepo: conflictoRepo,
            consultaContextoRepo: CrearContextoRepo(postulacionId, convocatoriaId),
            asignacionRepo: asignacionRepo,
            resultadoRepo: resultadoRepo,
            consolidador: consolidador,
            publicadorAuditoria: publicador,
            uow: uow);

        // Act
        var dto = await sut.HandleAsync(
            new RegistrarConflictoInteresCommand(
                postulacionId,
                ConflictoInteresMother.MotivoValidoPorDefecto,
                IpOrigen: ConflictoInteresMother.IpOrigenPorDefecto),
            CancellationToken.None);

        // Assert
        dto.RolDeclarante.Should().Be("COORDINADOR");
        dto.EstadoSeguimiento.Should().Be("DELEGACION_PENDIENTE");
        dto.UsuarioReemplazoDelegadoId.Should().BeNull();
        dto.TipoDelegado.Should().BeNull();
        dto.AsignacionReasignadaId.Should().BeNull();
        dto.AsignacionReemplazoId.Should().BeNull();
        dto.Irreversible.Should().BeTrue();

        await conflictoRepo.Received(1).AgregarAsync(Arg.Is<ConflictoInteres>(c => c.Id == dto.Id), Arg.Any<CancellationToken>());
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
        await publicador.Received(1).PublicarConflictoInteresRegistradoAsync(
            Arg.Is<EventoConflictoInteresRegistrado>(e =>
                e.ConflictoInteresId == dto.Id
                && e.RolDeclarante == "COORDINADOR"
                && e.EstadoSeguimiento == "DELEGACION_PENDIENTE"
                && e.AsignacionReasignadaId == null
                && e.AsignacionReemplazoId == null),
            Arg.Any<CancellationToken>());
        asignacionRepo.ReceivedCalls().Should().BeEmpty();
        resultadoRepo.ReceivedCalls().Should().BeEmpty();
        consolidador.ReceivedCalls().Should().BeEmpty();
    }

    // HU 39.2 (RF-39): Un coordinador puede declarar conflicto aunque exista un ranking CONFIRMADO.
    [Fact]
    public async Task RegistrarConflicto_DeCoordinadorConRankingConfirmado_PermiteDeclararEnDelegacionPendiente()
    {
        // Arrange (Stub con resultado confirmado + rol coordinador + Mock de salida)
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        resultadoRepo.ObtenerParaActualizarPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns(ResultadoConsolidadoMother.Confirmado(convocatoriaId, postulacionId));
        var uow = Substitute.For<IUnitOfWork>();

        var sut = CrearSut(
            usuario: ResultadoConsolidadoMother.UsuarioAutenticado(coordinadorId),
            permisos: CrearPermisos(RegistrarConflictoInteresCommandHandler.PermisoComitesGestionar),
            consultaContextoRepo: CrearContextoRepo(postulacionId, convocatoriaId),
            resultadoRepo: resultadoRepo,
            uow: uow);

        // Act
        var dto = await sut.HandleAsync(
            new RegistrarConflictoInteresCommand(postulacionId, ConflictoInteresMother.MotivoValidoPorDefecto),
            CancellationToken.None);

        // Assert
        dto.RolDeclarante.Should().Be("COORDINADOR");
        dto.EstadoSeguimiento.Should().Be("DELEGACION_PENDIENTE");
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // HU 39.1 (RF-39 / RF-35): Si el publicador de auditoría falla tras el commit, conserva la persistencia y registra el error.
    [Fact]
    public async Task RegistrarConflicto_CuandoPublicadorAuditoriaFalla_ConservaPersistenciaYRegistraError()
    {
        // Arrange (Stubs + publicador fallando + Mocks de persistencia y registrador de fallo)
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var errorBroker = new InvalidOperationException("Broker no disponible.");

        var publicador = Substitute.For<IPublicadorAuditoria>();
        publicador.PublicarConflictoInteresRegistradoAsync(
                Arg.Any<EventoConflictoInteresRegistrado>(),
                Arg.Any<CancellationToken>())
            .ThrowsAsync(errorBroker);
        var registradorFallo = Substitute.For<IRegistradorFalloAuditoria>();
        var uow = Substitute.For<IUnitOfWork>();

        var sut = CrearSut(
            usuario: ResultadoConsolidadoMother.UsuarioAutenticado(coordinadorId),
            permisos: CrearPermisos(RegistrarConflictoInteresCommandHandler.PermisoComitesGestionar),
            consultaContextoRepo: CrearContextoRepo(postulacionId, convocatoriaId),
            publicadorAuditoria: publicador,
            registradorFallo: registradorFallo,
            uow: uow);

        // Act
        var dto = await sut.HandleAsync(
            new RegistrarConflictoInteresCommand(postulacionId, ConflictoInteresMother.MotivoValidoPorDefecto),
            CancellationToken.None);

        // Assert
        dto.EstadoSeguimiento.Should().Be("DELEGACION_PENDIENTE");
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
        registradorFallo.Received(1).RegistrarErrorPublicacion(
            EventoConflictoInteresRegistrado.NombreAccion,
            dto.Id,
            errorBroker);
    }

    // INT-16 (RF-39 / RF-31 / RN-PLT-05): Evaluador con reemplazo automático publica desasignación y reasignación post-commit con fecha UTC-4 y cero PII.
    [Fact]
    public async Task RegistrarConflictoEvaluador_ConReemplazoAutomatico_PublicaDesasignacionYReasignacionPostCommit()
    {
        // Arrange (Stubs con suplente elegible + fecha límite en borde UTC-4 + Spies del publicador de comité)
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();
        var evaluadorC = UuidV7.Nuevo();
        var fechaLimiteBordeCaracas = new DateTimeOffset(2026, 12, 20, 23, 59, 59, TimeSpan.FromHours(-4));
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            convocatoriaId: convocatoriaId,
            jefaturaUsuarioId: evaluadorA,
            evaluadoresAdicionalesIds: [evaluadorB, evaluadorC]);
        var asignacionA = AsignacionEvaluacionMother.Pendiente(comite, evaluadorA, postulacionId, fechaLimite: fechaLimiteBordeCaracas);
        var asignacionB = AsignacionEvaluacionMother.Pendiente(comite, evaluadorB, postulacionId, fechaLimite: fechaLimiteBordeCaracas);

        var asignacionRepo = CrearAsignacionRepoConCargaVacia();
        asignacionRepo.ListarVigentesPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([asignacionA, asignacionB]);
        var consultaAsignacionRepo = Substitute.For<IConsultaAsignacionParaEvaluacionRepository>();
        consultaAsignacionRepo.ObtenerParaActualizarPorIdAsync(asignacionA.Id, Arg.Any<CancellationToken>())
            .Returns(asignacionA);
        var comiteRepo = Substitute.For<IComiteEvaluadorRepository>();
        comiteRepo.ObtenerPorIdAsync(comite.Id, Arg.Any<CancellationToken>()).Returns(comite);
        var consultaCodigo = Substitute.For<IConsultaCodigoExpedientePostulacion>();
        consultaCodigo.ObtenerCodigoOAlternativoAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns("POST-2026-CONF01");

        AsignacionEvaluacionDesasignadaPorConflictoPayload? desasignacionCapturada = null;
        EvaluadoresAsignadosAPostulacionPayload? reasignacionCapturada = null;
        var publicadorComite = Substitute.For<IPublicadorEventosComite>();
        publicadorComite.PublicarAsignacionDesasignadaPorConflictoAsync(
                Arg.Do<AsignacionEvaluacionDesasignadaPorConflictoPayload>(p => desasignacionCapturada = p),
                Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        publicadorComite.PublicarEvaluadoresAsignadosAsync(
                Arg.Do<EvaluadoresAsignadosAPostulacionPayload>(p => reasignacionCapturada = p),
                Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var sut = CrearSut(
            usuario: ResultadoConsolidadoMother.UsuarioAutenticado(evaluadorA),
            consultaContextoRepo: CrearContextoRepo(postulacionId, convocatoriaId),
            asignacionRepo: asignacionRepo,
            consultaAsignacionRepo: consultaAsignacionRepo,
            comiteRepo: comiteRepo,
            consultaCodigoExpediente: consultaCodigo,
            publicadorEventosComite: publicadorComite);

        // Act
        var dto = await sut.HandleAsync(
            new RegistrarConflictoInteresCommand(postulacionId, ConflictoInteresMother.MotivoValidoPorDefecto),
            CancellationToken.None);

        // Assert
        await publicadorComite.Received(1).PublicarAsignacionDesasignadaPorConflictoAsync(
            Arg.Any<AsignacionEvaluacionDesasignadaPorConflictoPayload>(),
            Arg.Any<CancellationToken>());
        await publicadorComite.Received(1).PublicarEvaluadoresAsignadosAsync(
            Arg.Any<EvaluadoresAsignadosAPostulacionPayload>(),
            Arg.Any<CancellationToken>());

        desasignacionCapturada.Should().NotBeNull();
        desasignacionCapturada!.AsignacionEvaluacionId.Should().Be(asignacionA.Id);
        desasignacionCapturada.EvaluadorId.Should().Be(evaluadorA);

        reasignacionCapturada.Should().NotBeNull();
        reasignacionCapturada!.ConvocatoriaId.Should().Be(comite.ConvocatoriaId);
        reasignacionCapturada.ProgramaBecaId.Should().Be(comite.ProgramaBecaId);
        reasignacionCapturada.NombrePrograma.Should().Be(comite.Nombre);
        reasignacionCapturada.FechaLimiteEvaluacion.Should().Be(new DateOnly(2026, 12, 20));
        reasignacionCapturada.Motivo.Should().Be(EvaluadoresAsignadosAPostulacionPayload.MotivoReasignacionConflicto);
        reasignacionCapturada.Asignaciones.Should().ContainSingle();
        reasignacionCapturada.Asignaciones[0].AsignacionEvaluacionId.Should().Be(dto.AsignacionReemplazoId!.Value);
        reasignacionCapturada.Asignaciones[0].EvaluadorId.Should().Be(evaluadorC);
        reasignacionCapturada.Asignaciones[0].CodigoExpediente.Should().Be("POST-2026-CONF01");

        var json = JsonSerializer.Serialize(reasignacionCapturada);
        json.Should().NotContain("ingresoFamiliar");
        json.Should().NotContain("cedula");
        json.Should().NotContain("motivoJustificado");
    }

    // INT-16 (RF-39 / RF-31): Evaluador sin suplente disponible publica solo la desasignación por conflicto y no emite reasignación.
    [Fact]
    public async Task RegistrarConflictoEvaluador_SinSuplenteDisponible_PublicaSoloDesasignacionPorConflicto()
    {
        // Arrange (Comité sin tercer evaluador disponible + Mock del publicador de comité)
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            convocatoriaId: convocatoriaId,
            jefaturaUsuarioId: evaluadorA,
            evaluadoresAdicionalesIds: [evaluadorB]);
        var asignacionA = AsignacionEvaluacionMother.Pendiente(comite, evaluadorA, postulacionId, fechaLimite: _fechaLimiteVigente);
        var asignacionB = AsignacionEvaluacionMother.Pendiente(comite, evaluadorB, postulacionId, fechaLimite: _fechaLimiteVigente);

        var asignacionRepo = CrearAsignacionRepoConCargaVacia();
        asignacionRepo.ListarVigentesPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([asignacionA, asignacionB]);
        var consultaAsignacionRepo = Substitute.For<IConsultaAsignacionParaEvaluacionRepository>();
        consultaAsignacionRepo.ObtenerParaActualizarPorIdAsync(asignacionA.Id, Arg.Any<CancellationToken>())
            .Returns(asignacionA);
        var comiteRepo = Substitute.For<IComiteEvaluadorRepository>();
        comiteRepo.ObtenerPorIdAsync(comite.Id, Arg.Any<CancellationToken>()).Returns(comite);
        var publicadorComite = Substitute.For<IPublicadorEventosComite>();

        var sut = CrearSut(
            usuario: ResultadoConsolidadoMother.UsuarioAutenticado(evaluadorA),
            consultaContextoRepo: CrearContextoRepo(postulacionId, convocatoriaId),
            asignacionRepo: asignacionRepo,
            consultaAsignacionRepo: consultaAsignacionRepo,
            comiteRepo: comiteRepo,
            publicadorEventosComite: publicadorComite);

        // Act
        await sut.HandleAsync(
            new RegistrarConflictoInteresCommand(postulacionId, ConflictoInteresMother.MotivoValidoPorDefecto),
            CancellationToken.None);

        // Assert
        await publicadorComite.Received(1).PublicarAsignacionDesasignadaPorConflictoAsync(
            Arg.Is<AsignacionEvaluacionDesasignadaPorConflictoPayload>(p =>
                p.AsignacionEvaluacionId == asignacionA.Id && p.EvaluadorId == evaluadorA),
            Arg.Any<CancellationToken>());
        await publicadorComite.DidNotReceiveWithAnyArgs().PublicarEvaluadoresAsignadosAsync(default!, default);
    }

    // INT-16 (RF-39): Rama de Coordinador no publica eventos de desasignación ni reasignación del comité.
    [Fact]
    public async Task RegistrarConflictoCoordinador_AlConfirmar_NoPublicaEventosDeComite()
    {
        // Arrange (Rol Coordinador + Mock del publicador de comité para verificar cero llamadas)
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var publicadorComite = Substitute.For<IPublicadorEventosComite>();

        var sut = CrearSut(
            usuario: ResultadoConsolidadoMother.UsuarioAutenticado(coordinadorId),
            permisos: CrearPermisos(RegistrarConflictoInteresCommandHandler.PermisoComitesGestionar),
            consultaContextoRepo: CrearContextoRepo(postulacionId, convocatoriaId),
            publicadorEventosComite: publicadorComite);

        // Act
        await sut.HandleAsync(
            new RegistrarConflictoInteresCommand(postulacionId, ConflictoInteresMother.MotivoValidoPorDefecto),
            CancellationToken.None);

        // Assert
        await publicadorComite.DidNotReceiveWithAnyArgs().PublicarAsignacionDesasignadaPorConflictoAsync(default!, default);
        await publicadorComite.DidNotReceiveWithAnyArgs().PublicarEvaluadoresAsignadosAsync(default!, default);
    }

    // INT-16 (RF-39 / DEC-08): Si GuardarCambiosAsync falla por concurrencia no publica eventos de comité.
    [Fact]
    public async Task RegistrarConflictoEvaluador_CuandoFallaCommit_NoPublicaEventosDeComite()
    {
        // Arrange (UoW falla en commit + Mock del publicador para verificar no-publicación)
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();
        var evaluadorC = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            convocatoriaId: convocatoriaId,
            jefaturaUsuarioId: evaluadorA,
            evaluadoresAdicionalesIds: [evaluadorB, evaluadorC]);
        var asignacionA = AsignacionEvaluacionMother.Pendiente(comite, evaluadorA, postulacionId, fechaLimite: _fechaLimiteVigente);
        var asignacionB = AsignacionEvaluacionMother.Pendiente(comite, evaluadorB, postulacionId, fechaLimite: _fechaLimiteVigente);

        var asignacionRepo = CrearAsignacionRepoConCargaVacia();
        asignacionRepo.ListarVigentesPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([asignacionA, asignacionB]);
        var consultaAsignacionRepo = Substitute.For<IConsultaAsignacionParaEvaluacionRepository>();
        consultaAsignacionRepo.ObtenerParaActualizarPorIdAsync(asignacionA.Id, Arg.Any<CancellationToken>())
            .Returns(asignacionA);
        var comiteRepo = Substitute.For<IComiteEvaluadorRepository>();
        comiteRepo.ObtenerPorIdAsync(comite.Id, Arg.Any<CancellationToken>()).Returns(comite);

        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(new AsignacionDuplicadaException());
        var publicadorComite = Substitute.For<IPublicadorEventosComite>();

        var sut = CrearSut(
            usuario: ResultadoConsolidadoMother.UsuarioAutenticado(evaluadorA),
            consultaContextoRepo: CrearContextoRepo(postulacionId, convocatoriaId),
            asignacionRepo: asignacionRepo,
            consultaAsignacionRepo: consultaAsignacionRepo,
            comiteRepo: comiteRepo,
            publicadorEventosComite: publicadorComite,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new RegistrarConflictoInteresCommand(postulacionId, ConflictoInteresMother.MotivoValidoPorDefecto),
            CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<ExcepcionConflictoConcurrencia>();
        await publicadorComite.DidNotReceiveWithAnyArgs().PublicarAsignacionDesasignadaPorConflictoAsync(default!, default);
        await publicadorComite.DidNotReceiveWithAnyArgs().PublicarEvaluadoresAsignadosAsync(default!, default);
    }
}
