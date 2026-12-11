using Ascenso.Postulaciones.Application.Consolidacion.Comandos.ConsolidarPostulacion;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Application.Tests.Dobles;
using Ascenso.Postulaciones.Application.Tests.ObjectMothers;
using Ascenso.Postulaciones.Domain.Asignaciones.Agregados;
using Ascenso.Postulaciones.Domain.Asignaciones.Entidades;
using Ascenso.Postulaciones.Domain.Comun;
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

namespace Ascenso.Postulaciones.Application.Tests.RF09_Consolidacion;

// RF-09 (HU 9.1): Caso de uso ConsolidarPostulacionCommandHandler — consolidación manual, automática, idempotencia y resolución de carrera C5.
public sealed class ConsolidarPostulacionCommandHandlerTests
{
    private static readonly DateTimeOffset _ahora =
        new(2026, 11, 26, 12, 0, 0, TimeSpan.Zero);

    private static ConsolidarPostulacionCommandHandler CrearSut(
        IUsuarioActual? usuario = null,
        IResultadoConsolidadoRepository? resultadoRepo = null,
        IConsultaDatosConsolidacionRepository? consultaDatosRepo = null,
        IProveedorParametrosConsolidacion? proveedorParametros = null,
        IUnitOfWork? uow = null)
    {
        if (proveedorParametros is null)
        {
            proveedorParametros = Substitute.For<IProveedorParametrosConsolidacion>();
            proveedorParametros
                .ObtenerParametrosAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
                .Returns(ParametrosConsolidacion.PorDefecto);
        }

        if (uow is null)
        {
            uow = Substitute.For<IUnitOfWork>();
            uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
        }

        return new ConsolidarPostulacionCommandHandler(
            usuario ?? ResultadoConsolidadoMother.UsuarioAutenticado(),
            resultadoRepo ?? Substitute.For<IResultadoConsolidadoRepository>(),
            consultaDatosRepo ?? Substitute.For<IConsultaDatosConsolidacionRepository>(),
            proveedorParametros,
            uow,
            new ConsolidarPostulacionCommandValidator(),
            new FakeTimeProvider(_ahora));
    }

    private static IConsultaDatosConsolidacionRepository CrearStubDatos(
        Guid postulacionId,
        IReadOnlyList<AsignacionEvaluacion> asignaciones,
        IReadOnlyList<Evaluacion> evaluaciones,
        AutorizacionExcepcionEvaluadorUnico? excepcion = null)
    {
        var repo = Substitute.For<IConsultaDatosConsolidacionRepository>();
        repo.ListarAsignacionesVigentesPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns(asignaciones);
        repo.ListarEvaluacionesDefinitivasPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns(evaluaciones);
        repo.ObtenerExcepcionEvaluadorUnicoPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns(excepcion);
        return repo;
    }

    // HU 9.1 (RF-09): PostulacionId vacío falla validación con CONSOLIDACION_INVALIDA y no persiste.
    [Fact]
    public async Task ConsolidarPostulacion_ConPostulacionIdVacio_LanzaValidacionYNoPersiste()
    {
        // Arrange (Dummies de puertos + Mock de UoW)
        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(resultadoRepo: resultadoRepo, uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new ConsolidarPostulacionCommand(Guid.Empty), CancellationToken.None);

        // Assert
        var ex = await accion.Should().ThrowAsync<ValidationException>();
        ex.Which.Errors.Should().ContainSingle(e => e.ErrorCode == ConsolidacionInvalidaException.CodigoError);
        resultadoRepo.ReceivedCalls().Should().BeEmpty();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 9.1 (RF-09): Consolidación manual sin usuario autenticado lanza NoAutenticadoException y no persiste.
    [Fact]
    public async Task ConsolidarPostulacion_SinUsuarioAutenticado_LanzaNoAutenticadoYNoPersiste()
    {
        // Arrange (Stub usuario no autenticado + Mock UoW)
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(usuario: ResultadoConsolidadoMother.UsuarioNoAutenticado(), uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new ConsolidarPostulacionCommand(UuidV7.Nuevo()));

        // Assert
        await accion.Should().ThrowAsync<NoAutenticadoException>();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 9.1 (RF-09): Consolidación manual exitosa crea resultado inicial con el actor autenticado y propaga CancellationToken.
    [Fact]
    public async Task ConsolidarPostulacion_ConDosEvaluacionesCompletas_CreaResultadoYPersiste()
    {
        // Arrange (Stubs de lectura + Mocks de escritura)
        using var cts = new CancellationTokenSource();
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var (a1, e1) = ResultadoConsolidadoMother.EvaluacionCompleta(convocatoriaId, postulacionId, 80.00m);
        var (a2, e2) = ResultadoConsolidadoMother.EvaluacionCompleta(convocatoriaId, postulacionId, 90.00m);

        var datosRepo = CrearStubDatos(postulacionId, [a1, a2], [e1, e2]);
        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        resultadoRepo.ObtenerParaActualizarPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns((ResultadoConsolidadoRanking?)null);

        ResultadoConsolidadoRanking? agregado = null;
        resultadoRepo.AgregarAsync(Arg.Do<ResultadoConsolidadoRanking>(r => agregado = r), cts.Token)
            .Returns(Task.CompletedTask);
        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(cts.Token).Returns(1);

        var sut = CrearSut(
            usuario: ResultadoConsolidadoMother.UsuarioAutenticado(coordinadorId),
            resultadoRepo: resultadoRepo,
            consultaDatosRepo: datosRepo,
            uow: uow);

        // Act
        var respuesta = await sut.HandleAsync(new ConsolidarPostulacionCommand(postulacionId), cts.Token);

        // Assert
        respuesta.EsCreacion.Should().BeTrue();
        respuesta.Resultado.PostulacionId.Should().Be(postulacionId);
        respuesta.Resultado.ConvocatoriaId.Should().Be(convocatoriaId);
        respuesta.Resultado.CantidadEvaluacionesValidas.Should().Be(2);
        respuesta.Resultado.PuntajeConsolidado.Should().Be(85.00m);
        respuesta.Resultado.DiferenciaEntreEvaluadores.Should().Be(10.00m);
        respuesta.Resultado.AlertaDiscrepancia.Should().BeFalse();
        respuesta.Resultado.EstadoConfirmacionRanking.Should().Be("PROVISIONAL");
        respuesta.Resultado.FechaConsolidacion.Should().Be(_ahora);

        agregado.Should().NotBeNull();
        agregado!.UsuarioCreacionId.Should().Be(coordinadorId);
        await resultadoRepo.Received(1).AgregarAsync(agregado, cts.Token);
        await uow.Received(1).GuardarCambiosAsync(cts.Token);
    }

    // HU 9.1 (RF-09): Cuando ya existe resultado y cambian las evaluaciones, recalcula sin agregar nuevo registro y guarda cambios.
    [Fact]
    public async Task ConsolidarPostulacion_CuandoCambianEvaluacionesSobreExistente_RecalculaYGuarda()
    {
        // Arrange (Stub con resultado existente + Mocks de escritura)
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var existente = ResultadoConsolidadoMother.ProvisionalConDiscrepancia(
            convocatoriaId, postulacionId, puntajeConsolidado: 82.50m, fechaConsolidacion: _ahora.AddHours(-2));

        var (a1, e1) = ResultadoConsolidadoMother.EvaluacionCompleta(convocatoriaId, postulacionId, 70.00m);
        var (a2, e2) = ResultadoConsolidadoMother.EvaluacionCompleta(convocatoriaId, postulacionId, 95.00m);
        var (a3, e3) = ResultadoConsolidadoMother.EvaluacionCompleta(convocatoriaId, postulacionId, 85.00m);

        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        resultadoRepo.ObtenerParaActualizarPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns(existente);
        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);

        var sut = CrearSut(
            resultadoRepo: resultadoRepo,
            consultaDatosRepo: CrearStubDatos(postulacionId, [a1, a2, a3], [e1, e2, e3]),
            uow: uow);

        // Act
        var respuesta = await sut.HandleAsync(new ConsolidarPostulacionCommand(postulacionId));

        // Assert
        respuesta.EsCreacion.Should().BeFalse();
        respuesta.Resultado.CantidadEvaluacionesValidas.Should().Be(3);
        respuesta.Resultado.PuntajeConsolidado.Should().Be(83.33m);
        respuesta.Resultado.Version.Should().Be(2);
        await resultadoRepo.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // HU 9.1 (RF-09): Cuando el snapshot coincide con el resultado existente retorna idempotentemente sin guardar cambios.
    [Fact]
    public async Task ConsolidarPostulacion_ConSnapshotIdenticoAlExistente_RetornaIdempotenteSinGuardar()
    {
        // Arrange (Stub con snapshot idéntico + Mocks de no-escritura)
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var existente = ResultadoConsolidadoMother.Provisional(
            convocatoriaId, postulacionId, puntajeConsolidado: 85.00m, fechaConsolidacion: _ahora.AddHours(-2));

        var (a1, e1) = ResultadoConsolidadoMother.EvaluacionCompleta(convocatoriaId, postulacionId, 80.00m);
        var (a2, e2) = ResultadoConsolidadoMother.EvaluacionCompleta(convocatoriaId, postulacionId, 90.00m);

        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        resultadoRepo.ObtenerParaActualizarPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns(existente);
        var uow = Substitute.For<IUnitOfWork>();

        var sut = CrearSut(
            resultadoRepo: resultadoRepo,
            consultaDatosRepo: CrearStubDatos(postulacionId, [a1, a2], [e1, e2]),
            uow: uow);

        // Act
        var respuesta = await sut.HandleAsync(new ConsolidarPostulacionCommand(postulacionId));

        // Assert
        respuesta.EsCreacion.Should().BeFalse();
        respuesta.Resultado.Version.Should().Be(1);
        await resultadoRepo.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 9.1 (RF-09): Modo manual con asignaciones sin completar lanza EvaluacionesPendientesParaConsolidarException (409).
    [Fact]
    public async Task ConsolidarPostulacion_ConAsignacionPendiente_LanzaEvaluacionesPendientesYNoPersiste()
    {
        // Arrange (Stub con asignación pendiente + Mock UoW)
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var (a1, e1) = ResultadoConsolidadoMother.EvaluacionCompleta(convocatoriaId, postulacionId, 80.00m);
        var a2Pendiente = ResultadoConsolidadoMother.AsignacionPendienteOEnProgreso(
            convocatoriaId, postulacionId, EstadoAsignacionEvaluacion.Pendiente);
        var uow = Substitute.For<IUnitOfWork>();

        var sut = CrearSut(
            consultaDatosRepo: CrearStubDatos(postulacionId, [a1, a2Pendiente], [e1]),
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new ConsolidarPostulacionCommand(postulacionId));

        // Assert
        await accion.Should()
            .ThrowAsync<EvaluacionesPendientesParaConsolidarException>()
            .Where(ex => ex.Codigo == "EVALUACIONES_PENDIENTES" && ex.EstadoHttp == 409);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 9.1 (RF-09): Modo manual sin asignaciones pendientes pero con 0 evaluaciones definitivas lanza EvaluadoresInsuficientesException (422).
    [Fact]
    public async Task ConsolidarPostulacion_SinAsignacionesPendientesYConCeroEvaluacionesDefinitivas_LanzaEvaluadoresInsuficientesYNoPersiste()
    {
        // Arrange (Stub sin asignaciones pendientes y sin evaluaciones definitivas + Mock UoW)
        var postulacionId = UuidV7.Nuevo();
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            consultaDatosRepo: CrearStubDatos(postulacionId, [], []),
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new ConsolidarPostulacionCommand(postulacionId));

        // Assert
        await accion.Should()
            .ThrowAsync<EvaluadoresInsuficientesException>()
            .Where(ex => ex.Codigo == "EVALUACIONES_INSUFICIENTES" && ex.EstadoHttp == 422);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 9.1 (RF-09 / RN-POS-04): Modo manual con 1 evaluación definitiva sin excepción autorizada lanza EvaluadoresInsuficientesException (422).
    [Fact]
    public async Task ConsolidarPostulacion_ConUnaEvaluacionSinExcepcion_LanzaEvaluadoresInsuficientesYNoPersiste()
    {
        // Arrange (Stub con una evaluación sin excepción + Mock UoW)
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var (a1, e1) = ResultadoConsolidadoMother.EvaluacionCompleta(convocatoriaId, postulacionId, 80.00m);
        var uow = Substitute.For<IUnitOfWork>();

        var sut = CrearSut(
            consultaDatosRepo: CrearStubDatos(postulacionId, [a1], [e1]),
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new ConsolidarPostulacionCommand(postulacionId));

        // Assert
        await accion.Should()
            .ThrowAsync<EvaluadoresInsuficientesException>()
            .Where(ex => ex.Codigo == "EVALUACIONES_INSUFICIENTES" && ex.EstadoHttp == 422);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 9.1 (RF-09 / HU 9.2): Cuando el resultado existente ya está CONFIRMADO rechaza con RankingYaConfirmadoException (409).
    [Fact]
    public async Task ConsolidarPostulacion_CuandoResultadoExistenteEstaConfirmado_LanzaRankingYaConfirmadoYNoPersiste()
    {
        // Arrange (Stub con agregado real en estado Confirmado + Mock UoW)
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var confirmado = ResultadoConsolidadoMother.Confirmado(convocatoriaId, postulacionId, fechaConsolidacion: _ahora.AddHours(-3));
        var (a1, e1) = ResultadoConsolidadoMother.EvaluacionCompleta(convocatoriaId, postulacionId, 80.00m);
        var (a2, e2) = ResultadoConsolidadoMother.EvaluacionCompleta(convocatoriaId, postulacionId, 90.00m);

        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        resultadoRepo.ObtenerParaActualizarPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns(confirmado);
        var uow = Substitute.For<IUnitOfWork>();

        var sut = CrearSut(
            resultadoRepo: resultadoRepo,
            consultaDatosRepo: CrearStubDatos(postulacionId, [a1, a2], [e1, e2]),
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new ConsolidarPostulacionCommand(postulacionId));

        // Assert
        await accion.Should()
            .ThrowAsync<RankingYaConfirmadoException>()
            .Where(ex => ex.Codigo == "RANKING_YA_CONFIRMADO" && ex.EstadoHttp == 409);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 9.1 (RF-09): Modo automático con Guid.Empty retorna null inmediatamente sin consultar ni persistir.
    [Fact]
    public async Task IntentarConsolidarAutomaticamente_ConPostulacionIdVacio_RetornaNullSinInvocarPuertos()
    {
        // Arrange (Dummies de puertos)
        var datosRepo = Substitute.For<IConsultaDatosConsolidacionRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(consultaDatosRepo: datosRepo, uow: uow);

        // Act
        var respuesta = await sut.IntentarConsolidarAutomaticamenteAsync(Guid.Empty);

        // Assert
        respuesta.Should().BeNull();
        datosRepo.ReceivedCalls().Should().BeEmpty();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 9.1 (RF-09): Modo automático con asignaciones pendientes retorna null sin persistir.
    [Fact]
    public async Task IntentarConsolidarAutomaticamente_ConAsignacionEnProgreso_RetornaNullYNoPersiste()
    {
        // Arrange (Stub con asignación en progreso + Mock UoW)
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var (a1, e1) = ResultadoConsolidadoMother.EvaluacionCompleta(convocatoriaId, postulacionId, 80.00m);
        var a2EnProgreso = ResultadoConsolidadoMother.AsignacionPendienteOEnProgreso(
            convocatoriaId, postulacionId, EstadoAsignacionEvaluacion.EnProgreso);
        var uow = Substitute.For<IUnitOfWork>();

        var sut = CrearSut(
            consultaDatosRepo: CrearStubDatos(postulacionId, [a1, a2EnProgreso], [e1]),
            uow: uow);

        // Act
        var respuesta = await sut.IntentarConsolidarAutomaticamenteAsync(postulacionId);

        // Assert
        respuesta.Should().BeNull();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 9.1 (RF-09): Modo automático con asignaciones completadas pero 0 evaluaciones definitivas retorna null sin persistir.
    [Fact]
    public async Task IntentarConsolidarAutomaticamente_ConAsignacionesCompletadasYCeroEvaluacionesDefinitivas_RetornaNullYNoPersiste()
    {
        // Arrange (Stub con asignación completada y 0 evaluaciones definitivas + Mock UoW)
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var (a1, _) = ResultadoConsolidadoMother.EvaluacionCompleta(convocatoriaId, postulacionId, 80.00m);
        var uow = Substitute.For<IUnitOfWork>();

        var sut = CrearSut(
            consultaDatosRepo: CrearStubDatos(postulacionId, [a1], []),
            uow: uow);

        // Act
        var respuesta = await sut.IntentarConsolidarAutomaticamenteAsync(postulacionId);

        // Assert
        respuesta.Should().BeNull();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 9.1 (RF-09): Modo automático con 1 evaluación definitiva sin excepción retorna null sin persistir.
    [Fact]
    public async Task IntentarConsolidarAutomaticamente_ConEvaluacionesInsuficientesSinExcepcion_RetornaNullYNoPersiste()
    {
        // Arrange (Stub con 1 evaluación sin excepción + Mock UoW)
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var (a1, e1) = ResultadoConsolidadoMother.EvaluacionCompleta(convocatoriaId, postulacionId, 80.00m);
        var uow = Substitute.For<IUnitOfWork>();

        var sut = CrearSut(
            consultaDatosRepo: CrearStubDatos(postulacionId, [a1], [e1]),
            uow: uow);

        // Act
        var respuesta = await sut.IntentarConsolidarAutomaticamenteAsync(postulacionId);

        // Assert
        respuesta.Should().BeNull();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 9.1 (RF-09 / RN-POS-04): Modo automático con 1 evaluación y excepción autorizada consolida con UsuarioSistema sin requerir usuario autenticado.
    [Fact]
    public async Task IntentarConsolidarAutomaticamente_ConExcepcionEvaluadorUnico_ConsolidaConUsuarioSistema()
    {
        // Arrange (Stub usuario no autenticado + Stubs de datos + Mocks de escritura)
        using var cts = new CancellationTokenSource();
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var autorizadorId = UuidV7.Nuevo();
        var (a1, e1) = ResultadoConsolidadoMother.EvaluacionCompleta(convocatoriaId, postulacionId, 88.50m);
        var excepcion = ResultadoConsolidadoMother.ExcepcionEvaluadorUnico(postulacionId, autorizadorId: autorizadorId);

        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        resultadoRepo.ObtenerParaActualizarPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns((ResultadoConsolidadoRanking?)null);

        ResultadoConsolidadoRanking? agregado = null;
        resultadoRepo.AgregarAsync(Arg.Do<ResultadoConsolidadoRanking>(r => agregado = r), cts.Token)
            .Returns(Task.CompletedTask);
        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(cts.Token).Returns(1);

        var sut = CrearSut(
            usuario: ResultadoConsolidadoMother.UsuarioNoAutenticado(),
            resultadoRepo: resultadoRepo,
            consultaDatosRepo: CrearStubDatos(postulacionId, [a1], [e1], excepcion),
            uow: uow);

        // Act
        var respuesta = await sut.IntentarConsolidarAutomaticamenteAsync(postulacionId, cts.Token);

        // Assert
        respuesta.Should().NotBeNull();
        respuesta!.EsCreacion.Should().BeTrue();
        respuesta.Resultado.ExcepcionEvaluadorUnico.Should().BeTrue();
        respuesta.Resultado.JustificacionEvaluadorUnico.Should().Be(excepcion.Justificacion);
        respuesta.Resultado.AutorizadorExcepcionId.Should().Be(autorizadorId);
        respuesta.Resultado.PuntajeConsolidado.Should().Be(88.50m);
        respuesta.Resultado.DiferenciaEntreEvaluadores.Should().Be(0.00m);
        respuesta.Resultado.AlertaDiscrepancia.Should().BeFalse();

        agregado.Should().NotBeNull();
        agregado!.UsuarioCreacionId.Should().Be(UsuarioSistema.Id);
        await uow.Received(1).GuardarCambiosAsync(cts.Token);
    }

    // HU 9.1 (RF-09 / C5): Tras duplicado concurrente, si el registro recargado coincide con el cálculo retorna idempotentemente sin segundo guardado.
    [Fact]
    public async Task IntentarConsolidarAutomaticamente_EnCarreraC5ConSnapshotCoincidente_RetornaIdempotente()
    {
        // Arrange (Stubs con conflicto C5 en primer guardado y recarga coincidente)
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var (a1, e1) = ResultadoConsolidadoMother.EvaluacionCompleta(convocatoriaId, postulacionId, 72.00m);
        var (a2, e2) = ResultadoConsolidadoMother.EvaluacionCompleta(convocatoriaId, postulacionId, 96.00m);
        var persistidoPorOtroHilo = ResultadoConsolidadoMother.ProvisionalConDiscrepancia(
            convocatoriaId, postulacionId, puntajeConsolidado: 84.00m, diferencia: 24.00m, fechaConsolidacion: _ahora);

        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        resultadoRepo.ObtenerParaActualizarPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns((ResultadoConsolidadoRanking?)null);
        resultadoRepo.RecargarParaActualizarPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns(persistidoPorOtroHilo);

        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(new ResultadoConsolidadoDuplicadoException());

        var sut = CrearSut(
            resultadoRepo: resultadoRepo,
            consultaDatosRepo: CrearStubDatos(postulacionId, [a1, a2], [e1, e2]),
            uow: uow);

        // Act
        var respuesta = await sut.IntentarConsolidarAutomaticamenteAsync(postulacionId);

        // Assert
        respuesta.Should().NotBeNull();
        respuesta!.EsCreacion.Should().BeFalse();
        respuesta.Resultado.Id.Should().Be(persistidoPorOtroHilo.Id);
        respuesta.Resultado.PuntajeConsolidado.Should().Be(84.00m);
        respuesta.Resultado.AlertaDiscrepancia.Should().BeTrue();
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // HU 9.1 (RF-09 / C5): Tras conflicto concurrente con nueva evaluación intermedia, recalcula y guarda en el reintento.
    [Fact]
    public async Task ConsolidarPostulacion_EnCarreraC5ConEvaluacionNueva_ReintentaYGuardaRecalculo()
    {
        // Arrange (Stub con 2 evaluaciones inicialmente y 3 tras conflicto + recarga con versión previa)
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var (a1, e1) = ResultadoConsolidadoMother.EvaluacionCompleta(convocatoriaId, postulacionId, 70.00m);
        var (a2, e2) = ResultadoConsolidadoMother.EvaluacionCompleta(convocatoriaId, postulacionId, 90.00m);
        var (a3, e3) = ResultadoConsolidadoMother.EvaluacionCompleta(convocatoriaId, postulacionId, 80.00m);

        var recargado = ResultadoConsolidadoMother.Provisional(
            convocatoriaId, postulacionId, puntajeConsolidado: 80.00m, cantidadEvaluacionesValidas: 2, fechaConsolidacion: _ahora.AddMinutes(-1));

        var datosRepo = Substitute.For<IConsultaDatosConsolidacionRepository>();
        datosRepo.ListarAsignacionesVigentesPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([a1, a2, a3]);
        datosRepo.ListarEvaluacionesDefinitivasPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([e1, e2], [e1, e2, e3]);
        datosRepo.ObtenerExcepcionEvaluadorUnicoPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns((AutorizacionExcepcionEvaluadorUnico?)null);

        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        resultadoRepo.ObtenerParaActualizarPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns((ResultadoConsolidadoRanking?)null);
        resultadoRepo.RecargarParaActualizarPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns(recargado);

        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromException<int>(new ExcepcionConflictoConcurrencia()), Task.FromResult(1));

        var sut = CrearSut(resultadoRepo: resultadoRepo, consultaDatosRepo: datosRepo, uow: uow);

        // Act
        var respuesta = await sut.HandleAsync(new ConsolidarPostulacionCommand(postulacionId));

        // Assert
        respuesta.EsCreacion.Should().BeFalse();
        respuesta.Resultado.CantidadEvaluacionesValidas.Should().Be(3);
        respuesta.Resultado.PuntajeConsolidado.Should().Be(80.00m);
        respuesta.Resultado.Version.Should().Be(2);
        await uow.Received(2).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // HU 9.1 (RF-09 / C5): Tras conflicto concurrente, si el registro recargado es null lanza ExcepcionConflictoConcurrencia.
    [Fact]
    public async Task ConsolidarPostulacion_EnCarreraC5ConRecargaNula_LanzaConflictoConcurrencia()
    {
        // Arrange (Stub con fallo C5 y recarga nula)
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var (a1, e1) = ResultadoConsolidadoMother.EvaluacionCompleta(convocatoriaId, postulacionId, 80.00m);
        var (a2, e2) = ResultadoConsolidadoMother.EvaluacionCompleta(convocatoriaId, postulacionId, 90.00m);

        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        resultadoRepo.ObtenerParaActualizarPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns((ResultadoConsolidadoRanking?)null);
        resultadoRepo.RecargarParaActualizarPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns((ResultadoConsolidadoRanking?)null);

        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(new ExcepcionConflictoConcurrencia());

        var sut = CrearSut(
            resultadoRepo: resultadoRepo,
            consultaDatosRepo: CrearStubDatos(postulacionId, [a1, a2], [e1, e2]),
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new ConsolidarPostulacionCommand(postulacionId));

        // Assert
        await accion.Should().ThrowAsync<ExcepcionConflictoConcurrencia>();
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // HU 9.1 (RF-09 / C5): Tras conflicto concurrente, si el registro recargado ya fue CONFIRMADO lanza RankingYaConfirmadoException.
    [Fact]
    public async Task ConsolidarPostulacion_EnCarreraC5ConRegistroRecargadoConfirmado_LanzaRankingYaConfirmado()
    {
        // Arrange (Stub con fallo C5 y recarga en estado Confirmado)
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var (a1, e1) = ResultadoConsolidadoMother.EvaluacionCompleta(convocatoriaId, postulacionId, 80.00m);
        var (a2, e2) = ResultadoConsolidadoMother.EvaluacionCompleta(convocatoriaId, postulacionId, 90.00m);
        var recargadoConfirmado = ResultadoConsolidadoMother.Confirmado(convocatoriaId, postulacionId, 85.00m);

        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        resultadoRepo.ObtenerParaActualizarPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns((ResultadoConsolidadoRanking?)null);
        resultadoRepo.RecargarParaActualizarPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns(recargadoConfirmado);

        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(new ResultadoConsolidadoDuplicadoException());

        var sut = CrearSut(
            resultadoRepo: resultadoRepo,
            consultaDatosRepo: CrearStubDatos(postulacionId, [a1, a2], [e1, e2]),
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new ConsolidarPostulacionCommand(postulacionId));

        // Assert
        await accion.Should().ThrowAsync<RankingYaConfirmadoException>();
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // HU 9.1 (RF-09 / C5 / RF-39): Tras conflicto concurrente, si la recarga ya no tiene evaluaciones definitivas lanza EvaluadoresInsuficientesException.
    [Fact]
    public async Task ConsolidarPostulacion_EnCarreraC5ConInvalidacionConcurrenteSinEvaluaciones_LanzaEvaluadoresInsuficientes()
    {
        // Arrange (Stub con 2 evaluaciones en primer intento y 0 tras conflicto concurrente)
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var (a1, e1) = ResultadoConsolidadoMother.EvaluacionCompleta(convocatoriaId, postulacionId, 80.00m);
        var (a2, e2) = ResultadoConsolidadoMother.EvaluacionCompleta(convocatoriaId, postulacionId, 90.00m);
        var recargado = ResultadoConsolidadoMother.Provisional(convocatoriaId, postulacionId, 85.00m);

        var datosRepo = Substitute.For<IConsultaDatosConsolidacionRepository>();
        datosRepo.ListarAsignacionesVigentesPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([a1, a2]);
        datosRepo.ListarEvaluacionesDefinitivasPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns(
                Task.FromResult<IReadOnlyList<Evaluacion>>([e1, e2]),
                Task.FromResult<IReadOnlyList<Evaluacion>>([]));
        datosRepo.ObtenerExcepcionEvaluadorUnicoPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns((AutorizacionExcepcionEvaluadorUnico?)null);

        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        resultadoRepo.ObtenerParaActualizarPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns((ResultadoConsolidadoRanking?)null);
        resultadoRepo.RecargarParaActualizarPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns(recargado);

        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(new ExcepcionConflictoConcurrencia());

        var sut = CrearSut(resultadoRepo: resultadoRepo, consultaDatosRepo: datosRepo, uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new ConsolidarPostulacionCommand(postulacionId));

        // Assert
        await accion.Should().ThrowAsync<EvaluadoresInsuficientesException>();
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // HU 9.1 (RF-09 / C5): Segundo conflicto al guardar recálculo retorna idempotentemente si la verificación coincide en PROVISIONAL.
    [Fact]
    public async Task ConsolidarPostulacion_EnSegundoConflictoC5ConVerificacionCoincidenteEnProvisional_RetornaIdempotente()
    {
        // Arrange (Stub con doble conflicto y verificación final coincidente con 3 evaluaciones)
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var (a1, e1) = ResultadoConsolidadoMother.EvaluacionCompleta(convocatoriaId, postulacionId, 70.00m);
        var (a2, e2) = ResultadoConsolidadoMother.EvaluacionCompleta(convocatoriaId, postulacionId, 80.00m);
        var (a3, e3) = ResultadoConsolidadoMother.EvaluacionCompleta(convocatoriaId, postulacionId, 90.00m);

        var recargadoDesactualizado = ResultadoConsolidadoMother.Provisional(
            convocatoriaId, postulacionId, puntajeConsolidado: 75.00m, cantidadEvaluacionesValidas: 2);
        var verificacionCoincidente = ResultadoConsolidadoRanking.Crear(
            new ResultadoCalculoConsolidacion(convocatoriaId, postulacionId, false, null, null, 3, 80.00m, 20.00m, 20.00m, false),
            _ahora,
            UsuarioSistema.Id);

        var datosRepo = Substitute.For<IConsultaDatosConsolidacionRepository>();
        datosRepo.ListarAsignacionesVigentesPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([a1, a2, a3]);
        datosRepo.ListarEvaluacionesDefinitivasPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([e1, e2], [e1, e2, e3], [e1, e2, e3]);
        datosRepo.ObtenerExcepcionEvaluadorUnicoPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns((AutorizacionExcepcionEvaluadorUnico?)null);

        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        resultadoRepo.ObtenerParaActualizarPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns((ResultadoConsolidadoRanking?)null);
        resultadoRepo.RecargarParaActualizarPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns(recargadoDesactualizado, verificacionCoincidente);

        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>())
            .Returns(
                Task.FromException<int>(new ExcepcionConflictoConcurrencia()),
                Task.FromException<int>(new ExcepcionConflictoConcurrencia()));

        var sut = CrearSut(resultadoRepo: resultadoRepo, consultaDatosRepo: datosRepo, uow: uow);

        // Act
        var respuesta = await sut.HandleAsync(new ConsolidarPostulacionCommand(postulacionId));

        // Assert
        respuesta.EsCreacion.Should().BeFalse();
        respuesta.Resultado.Id.Should().Be(verificacionCoincidente.Id);
        respuesta.Resultado.CantidadEvaluacionesValidas.Should().Be(3);
        respuesta.Resultado.PuntajeConsolidado.Should().Be(80.00m);
        await uow.Received(2).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // HU 9.1 (RF-09 / C5): Segundo conflicto al guardar recálculo relanza la excepción si la verificación diverge o es nula.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ConsolidarPostulacion_EnSegundoConflictoC5CuandoVerificacionDivergeOEsNula_RelanzaConflicto(
        bool verificacionEsNula)
    {
        // Arrange (Stub con doble conflicto y verificación divergente o nula)
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var (a1, e1) = ResultadoConsolidadoMother.EvaluacionCompleta(convocatoriaId, postulacionId, 70.00m);
        var (a2, e2) = ResultadoConsolidadoMother.EvaluacionCompleta(convocatoriaId, postulacionId, 80.00m);
        var (a3, e3) = ResultadoConsolidadoMother.EvaluacionCompleta(convocatoriaId, postulacionId, 90.00m);

        var recargadoDesactualizado = ResultadoConsolidadoMother.Provisional(
            convocatoriaId, postulacionId, puntajeConsolidado: 75.00m, cantidadEvaluacionesValidas: 2);
        ResultadoConsolidadoRanking? verificacionFinal = verificacionEsNula
            ? null
            : ResultadoConsolidadoMother.Provisional(
                convocatoriaId, postulacionId, puntajeConsolidado: 60.00m, cantidadEvaluacionesValidas: 2);

        var datosRepo = Substitute.For<IConsultaDatosConsolidacionRepository>();
        datosRepo.ListarAsignacionesVigentesPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([a1, a2, a3]);
        datosRepo.ListarEvaluacionesDefinitivasPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([e1, e2], [e1, e2, e3], [e1, e2, e3]);
        datosRepo.ObtenerExcepcionEvaluadorUnicoPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns((AutorizacionExcepcionEvaluadorUnico?)null);

        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        resultadoRepo.ObtenerParaActualizarPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns((ResultadoConsolidadoRanking?)null);
        resultadoRepo.RecargarParaActualizarPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns(recargadoDesactualizado, verificacionFinal);

        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>())
            .Returns(
                Task.FromException<int>(new ExcepcionConflictoConcurrencia()),
                Task.FromException<int>(new ExcepcionConflictoConcurrencia()));

        var sut = CrearSut(resultadoRepo: resultadoRepo, consultaDatosRepo: datosRepo, uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new ConsolidarPostulacionCommand(postulacionId));

        // Assert
        await accion.Should().ThrowAsync<ExcepcionConflictoConcurrencia>();
        await uow.Received(2).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }
}
