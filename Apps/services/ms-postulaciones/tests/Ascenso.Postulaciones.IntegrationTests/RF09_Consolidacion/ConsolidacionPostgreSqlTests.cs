using Ascenso.Postulaciones.Application.Asignaciones.Comandos.AutorizarExcepcionEvaluadorUnico;
using Ascenso.Postulaciones.Application.Consolidacion.Comandos.ConsolidarPostulacion;
using Ascenso.Postulaciones.Application.Consolidacion.Comandos.RevisarDiscrepanciaConsolidacion;
using Ascenso.Postulaciones.Application.Consolidacion.Interfaces;
using Ascenso.Postulaciones.Application.Consolidacion.Servicios;
using Ascenso.Postulaciones.Application.Evaluaciones.Comandos.EnviarEvaluacionDefinitiva;
using Ascenso.Postulaciones.Application.Evaluaciones.Comandos.GuardarBorradorEvaluacion;
using Ascenso.Postulaciones.Application.Evaluaciones.Servicios;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Domain.Asignaciones.Agregados;
using Ascenso.Postulaciones.Domain.Comites.Agregados;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Consolidacion.Agregados;
using Ascenso.Postulaciones.Domain.Consolidacion.ObjetosValor;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Evaluaciones.Agregados;
using Ascenso.Postulaciones.Domain.Evaluaciones.ObjetosValor;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Rubricas.Agregados;
using Ascenso.Postulaciones.Domain.Rubricas.Entidades;
using Ascenso.Postulaciones.Infrastructure;
using Ascenso.Postulaciones.Infrastructure.Adapters;
using Ascenso.Postulaciones.Infrastructure.Adapters.Mensajeria;
using Ascenso.Postulaciones.Infrastructure.Persistence;
using Ascenso.Postulaciones.Infrastructure.Persistence.Repositorios;
using Ascenso.Postulaciones.IntegrationTests.Compartido;
using Ascenso.Postulaciones.IntegrationTests.Persistencia;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Ascenso.Postulaciones.IntegrationTests.RF09_Consolidacion;

// RF-09 (HU 9.1): Persistencia real en PostgreSQL (Testcontainers) de consolidación — repositorios, filtros, excepción de evaluador único, CHECK/UK y concurrencia C5/C1.
[Collection(ColeccionPostgreSql.Nombre)]
public sealed class ConsolidacionPostgreSqlTests
{
    private static readonly DateTimeOffset _fechaBaseUtc = new(2026, 11, 26, 12, 0, 0, TimeSpan.Zero);

    private readonly PostgreSqlFixture _fixture;

    public ConsolidacionPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    // HU 9.1 (RF-09): Guardar, consultar sin rastreo, recargar rastreado y eliminar persisten y respetan timestamptz UTC y numeric(5,2).
    [Fact]
    public async Task GuardarRecargarYEliminar_ResultadoConsolidadoEnPostgreSql_RespetaTiposTrackingYRecarga()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var usuarioActorId = UuidV7.Nuevo();
        var fechaLocal = new DateTimeOffset(2026, 11, 26, 14, 15, 0, TimeSpan.FromHours(-4));
        var fechaUtc = fechaLocal.ToUniversalTime();
        var calculo = new ResultadoCalculoConsolidacion(
            convocatoriaId,
            postulacionId,
            excepcionEvaluadorUnico: false,
            justificacionEvaluadorUnico: null,
            autorizadorExcepcionId: null,
            cantidadEvaluacionesValidas: 3,
            puntajeConsolidado: 80.01m,
            diferenciaEntreEvaluadores: 20.01m,
            umbralDiscrepanciaAplicado: 20.00m,
            alertaDiscrepancia: true);
        Guid resultadoId;

        // Act
        await using (var contextoEscritura = _fixture.CrearContexto())
        {
            var repo = new ResultadoConsolidadoRepository(contextoEscritura);
            var resultado = ResultadoConsolidadoRanking.Crear(calculo, fechaLocal, usuarioActorId);
            resultadoId = resultado.Id;
            await repo.AgregarAsync(resultado);
            await contextoEscritura.GuardarCambiosAsync();
        }

        ResultadoConsolidadoRanking? leidoSinRastreo;
        int entradasTrasLectura;
        ResultadoConsolidadoRanking? recargado;
        ResultadoConsolidadoRanking? trasEliminar;

        await using (var contextoLectura = _fixture.CrearContexto())
        {
            var repo = new ResultadoConsolidadoRepository(contextoLectura);
            leidoSinRastreo = await repo.ObtenerPorPostulacionAsync(postulacionId);
            entradasTrasLectura = contextoLectura.ChangeTracker.Entries().Count();
        }

        await using (var contextoRecarga = _fixture.CrearContexto())
        {
            var repo = new ResultadoConsolidadoRepository(contextoRecarga);
            var rastreado = (await repo.ObtenerParaActualizarPorPostulacionAsync(postulacionId))!;
            rastreado.MarcarDiscrepanciaRevisada(
                "Cambio local descartado al recargar desde PostgreSQL.",
                fechaUtc.AddMinutes(5),
                usuarioActorId);
            recargado = await repo.RecargarParaActualizarPorPostulacionAsync(postulacionId);
            repo.Eliminar(recargado!);
            await contextoRecarga.GuardarCambiosAsync();
        }

        await using (var contextoVerificacion = _fixture.CrearContexto())
        {
            var repo = new ResultadoConsolidadoRepository(contextoVerificacion);
            trasEliminar = await repo.ObtenerPorPostulacionAsync(postulacionId);
        }

        // Assert
        entradasTrasLectura.Should().Be(0);
        leidoSinRastreo.Should().NotBeNull();
        leidoSinRastreo!.Id.Should().Be(resultadoId);
        leidoSinRastreo.ConvocatoriaId.Should().Be(convocatoriaId);
        leidoSinRastreo.PostulacionId.Should().Be(postulacionId);
        leidoSinRastreo.ExcepcionEvaluadorUnico.Should().BeFalse();
        leidoSinRastreo.JustificacionEvaluadorUnico.Should().BeNull();
        leidoSinRastreo.AutorizadorExcepcionId.Should().BeNull();
        leidoSinRastreo.CantidadEvaluacionesValidas.Should().Be(3);
        leidoSinRastreo.PuntajeConsolidado.Should().Be(80.01m);
        leidoSinRastreo.DiferenciaEntreEvaluadores.Should().Be(20.01m);
        leidoSinRastreo.UmbralDiscrepanciaAplicado.Should().Be(20.00m);
        leidoSinRastreo.AlertaDiscrepancia.Should().BeTrue();
        leidoSinRastreo.DiscrepanciaRevisada.Should().BeFalse();
        leidoSinRastreo.EstadoConfirmacionRanking.Should().Be(EstadoRanking.Provisional);
        leidoSinRastreo.FechaConsolidacion.Should().Be(fechaUtc);
        leidoSinRastreo.FechaConsolidacion.Offset.Should().Be(TimeSpan.Zero);
        leidoSinRastreo.FechaCreacion.Should().Be(fechaUtc);
        leidoSinRastreo.FechaCreacion.Offset.Should().Be(TimeSpan.Zero);
        leidoSinRastreo.Version.Should().Be(1);

        recargado.Should().NotBeNull();
        recargado!.DiscrepanciaRevisada.Should().BeFalse();
        recargado.Version.Should().Be(1);
        trasEliminar.Should().BeNull();
    }

    // HU 9.1 (RF-09 / RN-POS-07): La segunda evaluación definitiva consolida automáticamente, permite revisar discrepancia y filtra/ordena en PostgreSQL.
    [Fact]
    public async Task ConsolidacionAutomaticaYRevision_AlEnviarSegundaEvaluacionDefinitiva_ConsolidaRevisaYListaConFiltros()
    {
        // Arrange
        var (
            _,
            criterio,
            _,
            asignacion1A,
            asignacion1B,
            evaluador1A,
            evaluador1B,
            coordinadorId,
            postulacion1Id) = await SembrarEscenarioDosEvaluadoresAsync();

        // Act & Assert intermedio — Postulación 1: 80.00 y 90.00 -> 85.00, dif 10.00, alerta = false
        await GuardarYEnviarEvaluacionAsync(asignacion1A.Id, criterio.Id, 80.00m, evaluador1A, _fechaBaseUtc.AddMinutes(10));

        await using (var contextoIntermedio = _fixture.CrearContexto())
        {
            (await new ResultadoConsolidadoRepository(contextoIntermedio).ObtenerPorPostulacionAsync(postulacion1Id))
                .Should().BeNull();
        }

        await GuardarYEnviarEvaluacionAsync(asignacion1B.Id, criterio.Id, 90.00m, evaluador1B, _fechaBaseUtc.AddMinutes(15));

        var postulacion2Id = UuidV7.Nuevo();
        var (asignacion2AId, asignacion2BId) = await SembrarAsignacionesSegundaPostulacionAsync(
            asignacion1A.ComiteEvaluadorId,
            evaluador1A,
            evaluador1B,
            postulacion2Id,
            coordinadorId);

        // Postulación 2: 60.00 y 85.00 -> 72.50, dif 25.00, alerta = true
        await GuardarYEnviarEvaluacionAsync(asignacion2AId, criterio.Id, 60.00m, evaluador1A, _fechaBaseUtc.AddMinutes(25));
        await GuardarYEnviarEvaluacionAsync(asignacion2BId, criterio.Id, 85.00m, evaluador1B, _fechaBaseUtc.AddMinutes(30));

        var fechaRevision = _fechaBaseUtc.AddMinutes(40);
        await using (var contextoPendientes = _fixture.CrearContexto())
        {
            var pendientes = await new ResultadoConsolidadoRepository(contextoPendientes)
                .ListarPorConvocatoriaAsync(asignacion1A.ConvocatoriaId, true, false, 1, 10);
            pendientes.Total.Should().Be(1);
            pendientes.Items.Should().ContainSingle(r =>
                r.PostulacionId == postulacion2Id
                && r.PuntajeConsolidado == 72.50m
                && r.DiferenciaEntreEvaluadores == 25.00m
                && r.AlertaDiscrepancia
                && !r.DiscrepanciaRevisada);
        }

        await using (var contextoRevisar = _fixture.CrearContexto())
        {
            var handlerRevisar = new RevisarDiscrepanciaConsolidacionCommandHandler(
                new UsuarioActualFijo(coordinadorId),
                new ResultadoConsolidadoRepository(contextoRevisar),
                contextoRevisar,
                new RevisarDiscrepanciaConsolidacionCommandValidator(),
                new FakeTimeProvider(fechaRevision));

            var dtoRevisado = await handlerRevisar.HandleAsync(
                new RevisarDiscrepanciaConsolidacionCommand(
                    postulacion2Id,
                    "  Se revisaron ambas actas y se valida el promedio de 72.50 puntos.  "));

            dtoRevisado.DiscrepanciaRevisada.Should().BeTrue();
            dtoRevisado.ComentarioRevisionDiscrepancia.Should().Be(
                "Se revisaron ambas actas y se valida el promedio de 72.50 puntos.");
            dtoRevisado.RevisadoPorUsuarioId.Should().Be(coordinadorId);
            dtoRevisado.FechaRevisionDiscrepancia.Should().Be(fechaRevision);
            dtoRevisado.Version.Should().Be(2);
        }

        // Assert final
        await using var contextoFinal = _fixture.CrearContexto();
        var repoFinal = new ResultadoConsolidadoRepository(contextoFinal);
        var resultado1 = await repoFinal.ObtenerPorPostulacionAsync(postulacion1Id);
        var todos = await repoFinal.ListarPorConvocatoriaAsync(asignacion1A.ConvocatoriaId, null, null, 1, 10);
        var revisadas = await repoFinal.ListarPorConvocatoriaAsync(asignacion1A.ConvocatoriaId, true, true, 1, 10);

        resultado1.Should().NotBeNull();
        resultado1!.PuntajeConsolidado.Should().Be(85.00m);
        resultado1.DiferenciaEntreEvaluadores.Should().Be(10.00m);
        resultado1.AlertaDiscrepancia.Should().BeFalse();

        todos.Total.Should().Be(2);
        todos.Items.Select(r => r.PostulacionId).Should().Equal(postulacion1Id, postulacion2Id);
        revisadas.Total.Should().Be(1);
        revisadas.Items.Single().PostulacionId.Should().Be(postulacion2Id);
    }

    // HU 9.1 (RF-09 / RN-POS-07): La excepción de evaluador único consolida automáticamente tanto si se autoriza antes como después del envío definitivo.
    [Fact]
    public async Task ConsolidacionAutomatica_ConExcepcionEvaluadorUnicoAntesYDespues_ConsolidaConUnaSolaEvaluacion()
    {
        // Arrange
        var programaBecaId = UuidV7.Nuevo();
        var convocatoriaId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var evaluadorId = UuidV7.Nuevo();
        var fechaInicio = _fechaBaseUtc.AddHours(3);

        var rubrica = RubricaEvaluacion.Crear(programaBecaId, convocatoriaId, "Rúbrica Excepción", fechaInicio, coordinadorId);
        var criterio = rubrica.AgregarCriterio("Evaluación única", "Puntaje directo", 100.00m, 0.00m, 100.00m, fechaInicio.AddMinutes(1), coordinadorId);
        rubrica.Publicar(fechaInicio.AddMinutes(2), coordinadorId);

        var comite = ComiteEvaluador.Crear(programaBecaId, convocatoriaId, "Comité Excepción", evaluadorId, fechaInicio.AddMinutes(3), coordinadorId);
        var miembro = comite.Miembros.Single();

        Guid postulacionAntesId;
        Guid postulacionDespuesId;
        AsignacionEvaluacion asignacionAntes;
        AsignacionEvaluacion asignacionDespues;

        await using (var contextoSemilla = _fixture.CrearContexto())
        {
            var postulacionAntes = await SemillaPostulacionEvaluacionHelper.SembrarAsync(
                contextoSemilla,
                convocatoriaId,
                programaBecaId,
                EstadoPostulacion.EnEvaluacion,
                fechaInicio.AddMinutes(-20));
            var postulacionDespues = await SemillaPostulacionEvaluacionHelper.SembrarAsync(
                contextoSemilla,
                convocatoriaId,
                programaBecaId,
                EstadoPostulacion.EnEvaluacion,
                fechaInicio.AddMinutes(-15));

            postulacionAntesId = postulacionAntes.Id;
            postulacionDespuesId = postulacionDespues.Id;

            asignacionAntes = AsignacionEvaluacion.Crear(comite, miembro.Id, postulacionAntesId, fechaInicio.AddMinutes(4), fechaInicio.AddDays(7), coordinadorId);
            asignacionDespues = AsignacionEvaluacion.Crear(comite, miembro.Id, postulacionDespuesId, fechaInicio.AddMinutes(5), fechaInicio.AddDays(7), coordinadorId);

            contextoSemilla.Rubricas.Add(rubrica);
            contextoSemilla.ComitesEvaluadores.Add(comite);
            contextoSemilla.AsignacionesEvaluacion.AddRange(asignacionAntes, asignacionDespues);
            await contextoSemilla.GuardarCambiosAsync();
        }

        // Act — Caso A: excepción autorizada antes de enviar evaluación
        await using (var contextoExcepcionAntes = _fixture.CrearContexto())
        {
            var handler = CrearAutorizarExcepcionHandler(contextoExcepcionAntes, coordinadorId, new FakeTimeProvider(fechaInicio.AddMinutes(6)));
            await handler.HandleAsync(new AutorizarExcepcionEvaluadorUnicoCommand(
                postulacionAntesId,
                "Único especialista disponible antes de iniciar la evaluación."));
        }

        await GuardarYEnviarEvaluacionAsync(asignacionAntes.Id, criterio.Id, 88.50m, evaluadorId, fechaInicio.AddMinutes(10));

        // Act — Caso B: evaluación enviada antes de autorizar excepción
        await GuardarYEnviarEvaluacionAsync(asignacionDespues.Id, criterio.Id, 76.25m, evaluadorId, fechaInicio.AddMinutes(15));

        ResultadoConsolidadoRanking? resultadoAntesDeExcepcion;
        await using (var contextoIntermedio = _fixture.CrearContexto())
        {
            resultadoAntesDeExcepcion = await new ResultadoConsolidadoRepository(contextoIntermedio)
                .ObtenerPorPostulacionAsync(postulacionDespuesId);
        }

        await using (var contextoExcepcionDespues = _fixture.CrearContexto())
        {
            var handler = CrearAutorizarExcepcionHandler(contextoExcepcionDespues, coordinadorId, new FakeTimeProvider(fechaInicio.AddMinutes(20)));
            await handler.HandleAsync(new AutorizarExcepcionEvaluadorUnicoCommand(
                postulacionDespuesId,
                "Excepción autorizada cuando la única evaluación definitiva ya estaba completada."));
        }

        // Assert
        await using var contextoVerificar = _fixture.CrearContexto();
        var repo = new ResultadoConsolidadoRepository(contextoVerificar);
        var resultadoAntes = await repo.ObtenerPorPostulacionAsync(postulacionAntesId);
        var resultadoDespues = await repo.ObtenerPorPostulacionAsync(postulacionDespuesId);

        resultadoAntes.Should().NotBeNull();
        resultadoAntes!.ExcepcionEvaluadorUnico.Should().BeTrue();
        resultadoAntes.AutorizadorExcepcionId.Should().Be(coordinadorId);
        resultadoAntes.CantidadEvaluacionesValidas.Should().Be(1);
        resultadoAntes.PuntajeConsolidado.Should().Be(88.50m);
        resultadoAntes.DiferenciaEntreEvaluadores.Should().Be(0.00m);
        resultadoAntes.AlertaDiscrepancia.Should().BeFalse();

        resultadoAntesDeExcepcion.Should().BeNull();
        resultadoDespues.Should().NotBeNull();
        resultadoDespues!.ExcepcionEvaluadorUnico.Should().BeTrue();
        resultadoDespues.AutorizadorExcepcionId.Should().Be(coordinadorId);
        resultadoDespues.CantidadEvaluacionesValidas.Should().Be(1);
        resultadoDespues.PuntajeConsolidado.Should().Be(76.25m);
        resultadoDespues.DiferenciaEntreEvaluadores.Should().Be(0.00m);
        resultadoDespues.AlertaDiscrepancia.Should().BeFalse();
    }

    // HU 9.1 (RF-09 / RN-POS-07): ConsultaDatosConsolidacionRepository excluye estrictamente borradores, evaluaciones invalidadas y asignaciones reasignadas por conflicto.
    [Fact]
    public async Task ConsultaDatosConsolidacion_ConBorradoresYConflictos_ExcluyeNoDefinitivasYReasignadas()
    {
        // Arrange
        var (
            rubrica,
            criterio,
            comite,
            asignacion1,
            asignacion2,
            evaluador1Id,
            evaluador2Id,
            coordinadorId,
            postulacionId) = await SembrarEscenarioDosEvaluadoresAsync();

        var evaluadorInvalidadoId = UuidV7.Nuevo();
        var evaluadorBorradorId = UuidV7.Nuevo();

        await using (var contextoExtra = _fixture.CrearContexto())
        {
            var comiteRastreado = (await new ComiteEvaluadorRepository(contextoExtra)
                .ObtenerParaActualizarPorIdAsync(comite.Id))!;
            var miembroInvalidado = comiteRastreado.AgregarMiembro(evaluadorInvalidadoId, TipoEvaluador.Externo, _fechaBaseUtc.AddMinutes(7), coordinadorId);
            var miembroBorrador = comiteRastreado.AgregarMiembro(evaluadorBorradorId, TipoEvaluador.Interno, _fechaBaseUtc.AddMinutes(8), coordinadorId);

            var asignacionInvalidada = AsignacionEvaluacion.Crear(comiteRastreado, miembroInvalidado.Id, postulacionId, _fechaBaseUtc.AddMinutes(9), _fechaBaseUtc.AddDays(7), coordinadorId);
            var evalInvalidada = Evaluacion.CrearBorrador(asignacionInvalidada, rubrica, [new DatosCalificacionCriterio(criterio.Id, 20.00m, "Sesgada")], "Invalidada", _fechaBaseUtc.AddMinutes(10), evaluadorInvalidadoId);
            evalInvalidada.EnviarDefinitiva(rubrica, asignacionInvalidada.FechaLimiteEvaluacion, _fechaBaseUtc.AddMinutes(11), evaluadorInvalidadoId);

            var asignacionBorrador = AsignacionEvaluacion.Crear(comiteRastreado, miembroBorrador.Id, postulacionId, _fechaBaseUtc.AddMinutes(12), _fechaBaseUtc.AddDays(7), coordinadorId);
            var evalBorrador = Evaluacion.CrearBorrador(asignacionBorrador, rubrica, [new DatosCalificacionCriterio(criterio.Id, 10.00m, "Borrador")], "No enviada", _fechaBaseUtc.AddMinutes(13), evaluadorBorradorId);

            contextoExtra.AsignacionesEvaluacion.AddRange(asignacionInvalidada, asignacionBorrador);
            contextoExtra.Evaluaciones.AddRange(evalInvalidada, evalBorrador);
            await contextoExtra.GuardarCambiosAsync();

            await contextoExtra.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE postulaciones.asignaciones_evaluacion
                SET estado = 'REASIGNADA_POR_CONFLICTO'
                WHERE id IN ({asignacionInvalidada.Id}, {asignacionBorrador.Id})
                """);
            await contextoExtra.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE postulaciones.evaluaciones
                SET estado = 'INVALIDADA_POR_CONFLICTO',
                    motivo_invalidacion = 'Conflicto de interés declarado por parentesco.'
                WHERE id = {evalInvalidada.Id}
                """);
        }

        // Act
        await GuardarYEnviarEvaluacionAsync(asignacion1.Id, criterio.Id, 80.00m, evaluador1Id, _fechaBaseUtc.AddMinutes(20));
        await GuardarYEnviarEvaluacionAsync(asignacion2.Id, criterio.Id, 90.00m, evaluador2Id, _fechaBaseUtc.AddMinutes(25));

        // Assert
        await using var contextoVerificar = _fixture.CrearContexto();
        var repoDatos = new ConsultaDatosConsolidacionRepository(contextoVerificar);
        var asignacionesVigentes = await repoDatos.ListarAsignacionesVigentesPorPostulacionAsync(postulacionId);
        var definitivas = await repoDatos.ListarEvaluacionesDefinitivasPorPostulacionAsync(postulacionId);
        var consolidado = await new ResultadoConsolidadoRepository(contextoVerificar).ObtenerPorPostulacionAsync(postulacionId);

        asignacionesVigentes.Should().HaveCount(2);
        definitivas.Should().HaveCount(2);
        definitivas.Select(e => e.PuntajeTotalPonderado).Should().Equal(80.00m, 90.00m);
        consolidado.Should().NotBeNull();
        consolidado!.CantidadEvaluacionesValidas.Should().Be(2);
        consolidado.PuntajeConsolidado.Should().Be(85.00m);
        consolidado.DiferenciaEntreEvaluadores.Should().Be(10.00m);
        consolidado.AlertaDiscrepancia.Should().BeFalse();
    }

    // HU 9.1 (RF-09): El índice único ux_resultados_consolidados_ranking_postulacion traduce duplicados a 409 ResultadoConsolidadoDuplicadoException.
    [Fact]
    public async Task GuardarCambios_AlInsertarResultadoDuplicadoParaMismaPostulacion_Lanza409ResultadoConsolidadoDuplicado()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var actorId = UuidV7.Nuevo();
        var calculo = new ResultadoCalculoConsolidacion(
            convocatoriaId,
            postulacionId,
            excepcionEvaluadorUnico: false,
            justificacionEvaluadorUnico: null,
            autorizadorExcepcionId: null,
            cantidadEvaluacionesValidas: 2,
            puntajeConsolidado: 80.00m,
            diferenciaEntreEvaluadores: 10.00m,
            umbralDiscrepanciaAplicado: 20.00m,
            alertaDiscrepancia: false);

        await using (var contexto1 = _fixture.CrearContexto())
        {
            await new ResultadoConsolidadoRepository(contexto1)
                .AgregarAsync(ResultadoConsolidadoRanking.Crear(calculo, _fechaBaseUtc, actorId));
            await contexto1.GuardarCambiosAsync();
        }

        // Act
        await using var contextoDuplicado = _fixture.CrearContexto();
        await new ResultadoConsolidadoRepository(contextoDuplicado)
            .AgregarAsync(ResultadoConsolidadoRanking.Crear(calculo, _fechaBaseUtc.AddMinutes(1), actorId));
        var accion = () => contextoDuplicado.GuardarCambiosAsync();

        // Assert
        var ex = (await accion.Should().ThrowAsync<ResultadoConsolidadoDuplicadoException>()).Which;
        ex.Codigo.Should().Be(ResultadoConsolidadoDuplicadoException.CodigoError);
        ex.EstadoHttp.Should().Be(409);
    }

    // HU 9.1 (RF-09): Las 7 restricciones CHECK de consolidación en PostgreSQL rechazan filas corruptas con su nombre exacto.
    [Theory]
    [MemberData(nameof(CasosViolacionCheckConsolidacion))]
    public async Task InsertarFilaDirecta_CuandoViolaCheckDeConsolidacion_RechazaConCheckViolationEsperada(
        CasoCheckConsolidacion caso)
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var actorId = UuidV7.Nuevo();
        Guid? autorizadorId = caso.ConAutorizador ? actorId : null;
        Guid? revisorId = caso.ConRevisor ? actorId : null;
        DateTimeOffset? fechaRevision = caso.ConRevisor ? _fechaBaseUtc : null;
        await using var contextoSql = _fixture.CrearContexto();

        // Act
        var accion = () => contextoSql.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO postulaciones.resultados_consolidados_ranking
                (id, convocatoria_id, postulacion_id, excepcion_evaluador_unico, justificacion_evaluador_unico,
                 autorizador_excepcion_id, cantidad_evaluaciones_validas, puntaje_consolidado,
                 diferencia_entre_evaluadores, umbral_discrepancia_aplicado, alerta_discrepancia,
                 discrepancia_revisada, comentario_revision_discrepancia, revisado_por_usuario_id,
                 fecha_revision_discrepancia, estado_confirmacion_ranking, fecha_consolidacion,
                 fecha_creacion, usuario_creacion_id, fecha_ultima_modificacion, usuario_modificacion_id, version)
            VALUES
                ({UuidV7.Nuevo()}, {convocatoriaId}, {UuidV7.Nuevo()}, {caso.Excepcion}, {caso.JustificacionExcepcion},
                 {autorizadorId}, {caso.CantidadEvaluaciones}, {caso.PuntajeConsolidado},
                 {caso.Diferencia}, {caso.Umbral}, {caso.Alerta},
                 {caso.Revisada}, {caso.ComentarioRevision}, {revisorId},
                 {fechaRevision}, {caso.Estado}, {_fechaBaseUtc},
                 {_fechaBaseUtc}, {actorId}, {_fechaBaseUtc}, {actorId}, {1})
            """);

        // Assert
        var pgEx = (await accion.Should().ThrowAsync<PostgresException>()).Which;
        pgEx.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
        pgEx.ConstraintName.Should().Be(caso.NombreCheckEsperado);
    }

    // HU 9.1 (RF-09 / C5): Dos evaluadores enviando su definitiva simultáneamente con barrera C5 completan sin error y persisten una sola fila determinista.
    [Fact]
    public async Task ConcurrenciaEnvioDefinitivaC5_ConDosEvaluadoresSimultaneos_CompletaAmbosYPersisteUnaSolaFila()
    {
        // Arrange
        var (
            _,
            criterio,
            _,
            asignacion1,
            asignacion2,
            evaluador1Id,
            evaluador2Id,
            _,
            postulacionId) = await SembrarEscenarioDosEvaluadoresAsync();

        await GuardarBorradorAsync(asignacion1.Id, criterio.Id, 72.00m, evaluador1Id, _fechaBaseUtc.AddMinutes(10));
        await GuardarBorradorAsync(asignacion2.Id, criterio.Id, 96.00m, evaluador2Id, _fechaBaseUtc.AddMinutes(11));

        var envioConfirmado1 = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var envioConfirmado2 = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var barreraPostEnvio = Task.WhenAll(envioConfirmado1.Task, envioConfirmado2.Task);

        var listoInsertar1 = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var listoInsertar2 = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var barreraInsercion = Task.WhenAll(listoInsertar1.Task, listoInsertar2.Task);

        // Act
        var tarea1 = Task.Run(() => EjecutarEnvioSimultaneoC5Async(
            asignacion1.Id,
            evaluador1Id,
            envioConfirmado1,
            barreraPostEnvio,
            listoInsertar1,
            barreraInsercion));
        var tarea2 = Task.Run(() => EjecutarEnvioSimultaneoC5Async(
            asignacion2.Id,
            evaluador2Id,
            envioConfirmado2,
            barreraPostEnvio,
            listoInsertar2,
            barreraInsercion));

        var resultadosEnvio = await Task.WhenAll(tarea1, tarea2);

        // Assert
        resultadosEnvio.Should().OnlyContain(estado => estado == "ENVIADA_DEFINITIVA");

        await using var contextoVerificacion = _fixture.CrearContexto();
        var filas = await contextoVerificacion.ResultadosConsolidadosRanking
            .AsNoTracking()
            .Where(r => r.PostulacionId == postulacionId)
            .ToListAsync();

        filas.Should().ContainSingle();
        var consolidado = filas[0];
        consolidado.CantidadEvaluacionesValidas.Should().Be(2);
        consolidado.PuntajeConsolidado.Should().Be(84.00m);
        consolidado.DiferenciaEntreEvaluadores.Should().Be(24.00m);
        consolidado.UmbralDiscrepanciaAplicado.Should().Be(20.00m);
        consolidado.AlertaDiscrepancia.Should().BeTrue();
        consolidado.DiscrepanciaRevisada.Should().BeFalse();
        consolidado.ExcepcionEvaluadorUnico.Should().BeFalse();
        consolidado.EstadoConfirmacionRanking.Should().Be(EstadoRanking.Provisional);
    }

    // HU 9.1 (RF-09 / C1): Dos coordinadores revisando simultáneamente la misma discrepancia ejecutan una revisión y rechazan la otra con 409 ConflictoConcurrencia.
    [Fact]
    public async Task ConcurrenciaRevisionDiscrepanciaC1_ConDosCoordinadoresSimultaneos_RechazaSegundaCon409ConflictoConcurrencia()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var coordinador1Id = UuidV7.Nuevo();
        var coordinador2Id = UuidV7.Nuevo();

        await using (var contextoSemilla = _fixture.CrearContexto())
        {
            var resultadoInicial = ResultadoConsolidadoRanking.Crear(
                new ResultadoCalculoConsolidacion(
                    convocatoriaId,
                    postulacionId,
                    excepcionEvaluadorUnico: false,
                    justificacionEvaluadorUnico: null,
                    autorizadorExcepcionId: null,
                    cantidadEvaluacionesValidas: 2,
                    puntajeConsolidado: 75.00m,
                    diferenciaEntreEvaluadores: 30.00m,
                    umbralDiscrepanciaAplicado: 20.00m,
                    alertaDiscrepancia: true),
                _fechaBaseUtc,
                coordinador1Id);

            await new ResultadoConsolidadoRepository(contextoSemilla).AgregarAsync(resultadoInicial);
            await contextoSemilla.GuardarCambiosAsync();
        }

        var cargadoA = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cargadoB = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var barreraLectura = Task.WhenAll(cargadoA.Task, cargadoB.Task);

        // Act
        var tareaA = Task.Run(() => IntentarRevisionConcurrenteC1Async(
            postulacionId,
            coordinador1Id,
            "Revisión concurrente del coordinador A.",
            _fechaBaseUtc.AddMinutes(5),
            cargadoA,
            barreraLectura));
        var tareaB = Task.Run(() => IntentarRevisionConcurrenteC1Async(
            postulacionId,
            coordinador2Id,
            "Revisión concurrente del coordinador B.",
            _fechaBaseUtc.AddMinutes(6),
            cargadoB,
            barreraLectura));

        var resultados = await Task.WhenAll(tareaA, tareaB);

        // Assert
        resultados.Count(r => r.Exito).Should().Be(1);
        resultados.Count(r => r.ConflictoConcurrencia409).Should().Be(1);

        await using var contextoVerificar = _fixture.CrearContexto();
        var persistido = (await new ResultadoConsolidadoRepository(contextoVerificar)
            .ObtenerPorPostulacionAsync(postulacionId))!;
        persistido.Version.Should().Be(2);
        persistido.DiscrepanciaRevisada.Should().BeTrue();
    }

    // HU 9.1 (RF-09): Los repositorios de consolidación rechazan argumentos inválidos y se registran en DI con ConsolidacionOptions.
    [Fact]
    public async Task RepositoriosConsolidacion_ConArgumentosInvalidosYRegistroDi_CumplenContratoEsperado()
    {
        // Arrange
        var ctorResultadoNulo = () => new ResultadoConsolidadoRepository(null!);
        var ctorDatosNulo = () => new ConsultaDatosConsolidacionRepository(null!);
        await using var contexto = _fixture.CrearContexto();
        var repoResultado = new ResultadoConsolidadoRepository(contexto);
        var repoDatos = new ConsultaDatosConsolidacionRepository(contexto);

        var servicios = new ServiceCollection();
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ServiciosExternos:Plataforma:UrlBase"] = "http://localhost:5001",
                ["ServiciosExternos:Programas:UrlBase"] = "http://localhost:5002",
                ["ServiciosExternos:TimeoutSegundos"] = "3",
                ["Consolidacion:EvaluadoresMinimosRequeridos"] = "3",
                ["Consolidacion:UmbralDiscrepanciaPuntos"] = "18.50"
            })
            .Build();

        // Act
        servicios.AgregarInfraestructuraPostulaciones(PostulacionesDbContextFactory.CadenaConexionPorDefecto, configuracion);
        await using var proveedor = servicios.BuildServiceProvider();
        var opciones = proveedor.GetRequiredService<IOptions<ConsolidacionOptions>>().Value;

        // Assert
        ctorResultadoNulo.Should().Throw<ArgumentNullException>();
        ctorDatosNulo.Should().Throw<ArgumentNullException>();

        await FluentActions.Awaiting(() => repoResultado.ObtenerPorPostulacionAsync(Guid.Empty))
            .Should().ThrowAsync<ArgumentException>();
        await FluentActions.Awaiting(() => repoResultado.ObtenerParaActualizarPorPostulacionAsync(Guid.Empty))
            .Should().ThrowAsync<ArgumentException>();
        await FluentActions.Awaiting(() => repoResultado.RecargarParaActualizarPorPostulacionAsync(Guid.Empty))
            .Should().ThrowAsync<ArgumentException>();
        await FluentActions.Awaiting(() => repoResultado.ListarPorConvocatoriaAsync(Guid.Empty, null, null, 1, 10))
            .Should().ThrowAsync<ArgumentException>();
        await FluentActions.Awaiting(() => repoResultado.ListarPorConvocatoriaAsync(UuidV7.Nuevo(), null, null, 0, 10))
            .Should().ThrowAsync<ArgumentOutOfRangeException>();
        await FluentActions.Awaiting(() => repoResultado.ListarPorConvocatoriaAsync(UuidV7.Nuevo(), null, null, 1, 0))
            .Should().ThrowAsync<ArgumentOutOfRangeException>();
        await FluentActions.Awaiting(() => repoResultado.ListarPorConvocatoriaAsync(UuidV7.Nuevo(), null, null, 1, 101))
            .Should().ThrowAsync<ArgumentOutOfRangeException>();
        await FluentActions.Awaiting(() => repoResultado.AgregarAsync(null!))
            .Should().ThrowAsync<ArgumentNullException>();
        FluentActions.Invoking(() => repoResultado.Eliminar(null!))
            .Should().Throw<ArgumentNullException>();

        await FluentActions.Awaiting(() => repoDatos.ListarAsignacionesVigentesPorPostulacionAsync(Guid.Empty))
            .Should().ThrowAsync<ArgumentException>();
        await FluentActions.Awaiting(() => repoDatos.ListarEvaluacionesDefinitivasPorPostulacionAsync(Guid.Empty))
            .Should().ThrowAsync<ArgumentException>();
        await FluentActions.Awaiting(() => repoDatos.ObtenerExcepcionEvaluadorUnicoPorPostulacionAsync(Guid.Empty))
            .Should().ThrowAsync<ArgumentException>();

        servicios.Should().Contain(d => d.ServiceType == typeof(IResultadoConsolidadoRepository) && d.ImplementationType == typeof(ResultadoConsolidadoRepository) && d.Lifetime == ServiceLifetime.Scoped);
        servicios.Should().Contain(d => d.ServiceType == typeof(IConsultaDatosConsolidacionRepository) && d.ImplementationType == typeof(ConsultaDatosConsolidacionRepository) && d.Lifetime == ServiceLifetime.Scoped);
        servicios.Should().Contain(d => d.ServiceType == typeof(IProveedorParametrosConsolidacion) && d.ImplementationType == typeof(ProveedorParametrosConsolidacionConfigurado) && d.Lifetime == ServiceLifetime.Scoped);
        opciones.EvaluadoresMinimosRequeridos.Should().Be(3);
        opciones.UmbralDiscrepanciaPuntos.Should().Be(18.50m);
    }

    public sealed record CasoCheckConsolidacion(
        string Estado,
        bool Excepcion,
        string? JustificacionExcepcion,
        bool ConAutorizador,
        int CantidadEvaluaciones,
        decimal PuntajeConsolidado,
        decimal Diferencia,
        decimal Umbral,
        bool Alerta,
        bool Revisada,
        string? ComentarioRevision,
        bool ConRevisor,
        string NombreCheckEsperado);

    public static TheoryData<CasoCheckConsolidacion> CasosViolacionCheckConsolidacion() => new()
    {
        new("INVALIDO", false, null, false, 2, 80.00m, 10.00m, 20.00m, false, false, null, false, "ck_resultados_consolidados_estado_valido"),
        new("PROVISIONAL", false, null, false, 2, 105.00m, 10.00m, 20.00m, false, false, null, false, "ck_resultados_consolidados_puntaje_rango"),
        new("PROVISIONAL", false, null, false, 2, 80.00m, -1.00m, 20.00m, false, false, null, false, "ck_resultados_consolidados_diferencia_rango"),
        new("PROVISIONAL", false, null, false, 2, 80.00m, 10.00m, 0.00m, true, false, null, false, "ck_resultados_consolidados_umbral_rango"),
        new("PROVISIONAL", true, null, true, 1, 80.00m, 0.00m, 20.00m, false, false, null, false, "ck_resultados_consolidados_excepcion_coherente"),
        new("PROVISIONAL", false, null, false, 2, 80.00m, 10.00m, 20.00m, true, false, null, false, "ck_resultados_consolidados_alerta_coherente"),
        new("PROVISIONAL", false, null, false, 2, 80.00m, 10.00m, 20.00m, false, true, "Revisión incoherente sin alerta activa", true, "ck_resultados_consolidados_revision_coherente")
    };

    private async Task<(
        RubricaEvaluacion Rubrica,
        CriterioEvaluacion Criterio,
        ComiteEvaluador Comite,
        AsignacionEvaluacion Asignacion1,
        AsignacionEvaluacion Asignacion2,
        Guid Evaluador1Id,
        Guid Evaluador2Id,
        Guid CoordinadorId,
        Guid PostulacionId)> SembrarEscenarioDosEvaluadoresAsync()
    {
        var programaBecaId = UuidV7.Nuevo();
        var convocatoriaId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var evaluador1Id = UuidV7.Nuevo();
        var evaluador2Id = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();

        var rubrica = RubricaEvaluacion.Crear(programaBecaId, convocatoriaId, "Rúbrica Consolidación PG", _fechaBaseUtc, coordinadorId);
        var criterio = rubrica.AgregarCriterio("Evaluación global", "Escala 0 a 100", 100.00m, 0.00m, 100.00m, _fechaBaseUtc.AddMinutes(1), coordinadorId);
        rubrica.Publicar(_fechaBaseUtc.AddMinutes(2), coordinadorId);

        var comite = ComiteEvaluador.Crear(programaBecaId, convocatoriaId, "Comité Consolidación PG", evaluador1Id, _fechaBaseUtc.AddMinutes(3), coordinadorId);
        var miembro1 = comite.Miembros.Single();
        var miembro2 = comite.AgregarMiembro(evaluador2Id, TipoEvaluador.Externo, _fechaBaseUtc.AddMinutes(4), coordinadorId);

        var asignacion1 = AsignacionEvaluacion.Crear(comite, miembro1.Id, postulacionId, _fechaBaseUtc.AddMinutes(5), _fechaBaseUtc.AddDays(7), coordinadorId);
        var asignacion2 = AsignacionEvaluacion.Crear(comite, miembro2.Id, postulacionId, _fechaBaseUtc.AddMinutes(6), _fechaBaseUtc.AddDays(7), coordinadorId);

        await using var contextoSemilla = _fixture.CrearContexto();
        contextoSemilla.Rubricas.Add(rubrica);
        contextoSemilla.ComitesEvaluadores.Add(comite);
        contextoSemilla.AsignacionesEvaluacion.AddRange(asignacion1, asignacion2);
        await contextoSemilla.GuardarCambiosAsync();

        return (rubrica, criterio, comite, asignacion1, asignacion2, evaluador1Id, evaluador2Id, coordinadorId, postulacionId);
    }

    private async Task<(Guid Asignacion2AId, Guid Asignacion2BId)> SembrarAsignacionesSegundaPostulacionAsync(
        Guid comiteId,
        Guid evaluador1Id,
        Guid evaluador2Id,
        Guid postulacion2Id,
        Guid coordinadorId)
    {
        await using var contexto = _fixture.CrearContexto();
        var comiteLeido = (await new ComiteEvaluadorRepository(contexto).ObtenerPorIdAsync(comiteId))!;
        var miembro1 = comiteLeido.Miembros.First(m => m.UsuarioEvaluadorId == evaluador1Id);
        var miembro2 = comiteLeido.Miembros.First(m => m.UsuarioEvaluadorId == evaluador2Id);

        var asig2A = AsignacionEvaluacion.Crear(comiteLeido, miembro1.Id, postulacion2Id, _fechaBaseUtc.AddMinutes(20), _fechaBaseUtc.AddDays(7), coordinadorId);
        var asig2B = AsignacionEvaluacion.Crear(comiteLeido, miembro2.Id, postulacion2Id, _fechaBaseUtc.AddMinutes(21), _fechaBaseUtc.AddDays(7), coordinadorId);
        contexto.AsignacionesEvaluacion.AddRange(asig2A, asig2B);
        await contexto.GuardarCambiosAsync();
        return (asig2A.Id, asig2B.Id);
    }

    private async Task GuardarBorradorAsync(
        Guid asignacionId,
        Guid criterioId,
        decimal puntaje,
        Guid evaluadorId,
        DateTimeOffset instante)
    {
        await using var contexto = _fixture.CrearContexto();
        var handler = CrearGuardarBorradorHandler(contexto, evaluadorId, new FakeTimeProvider(instante));
        await handler.HandleAsync(new GuardarBorradorEvaluacionCommand(
            asignacionId,
            [new DatosCalificacionCriterioCommand(criterioId, puntaje, "Calificación registrada")],
            "Evaluación completa"));
    }

    private async Task GuardarYEnviarEvaluacionAsync(
        Guid asignacionId,
        Guid criterioId,
        decimal puntaje,
        Guid evaluadorId,
        DateTimeOffset instante)
    {
        await GuardarBorradorAsync(asignacionId, criterioId, puntaje, evaluadorId, instante);

        await using var contextoEnviar = _fixture.CrearContexto();
        var enviarHandler = CrearEnviarDefinitivaConConsolidacionRealHandler(
            contextoEnviar,
            evaluadorId,
            new FakeTimeProvider(instante.AddMinutes(1)));
        await enviarHandler.HandleAsync(new EnviarEvaluacionDefinitivaCommand(asignacionId));
    }

    private async Task<string> EjecutarEnvioSimultaneoC5Async(
        Guid asignacionId,
        Guid evaluadorId,
        TaskCompletionSource senalEnvioPropio,
        Task barreraPostEnvio,
        TaskCompletionSource senalConsolidadoPropio,
        Task barreraInsercionConsolidado)
    {
        await using var contexto = _fixture.CrearContexto();
        var timeProvider = new FakeTimeProvider(_fechaBaseUtc.AddMinutes(20));

        var uowConBarrera = new UnitOfWorkConBarreraPrimeraLlamada(contexto, senalConsolidadoPropio, barreraInsercionConsolidado);
        var consolidarHandler = new ConsolidarPostulacionCommandHandler(
            new UsuarioActualFijo(evaluadorId),
            new ResultadoConsolidadoRepository(contexto),
            new ConsultaDatosConsolidacionRepository(contexto),
            new ProveedorParametrosConsolidacionConfigurado(Options.Create(new ConsolidacionOptions())),
            uowConBarrera,
            new ConsolidarPostulacionCommandValidator(),
            timeProvider);

        var consolidadorConBarrera = new ConsolidadorConBarreraPrevia(
            new ConsolidadorPostulacionEvaluacionAdapter(consolidarHandler),
            senalEnvioPropio,
            barreraPostEnvio);

        var enviarHandler = new EnviarEvaluacionDefinitivaCommandHandler(
            new UsuarioActualFijo(evaluadorId),
            new ConsultaAsignacionParaEvaluacionRepository(contexto),
            new ConvocatoriaEvaluacionAbiertaFija(timeProvider),
            new EvaluacionRepository(contexto),
            new ComiteEvaluadorRepository(contexto),
            new ConsultaRubricaParaEvaluacionRepository(contexto),
            new BloqueadorRubricaEvaluacionAdapter(new RubricaRepository(contexto), timeProvider),
            consolidadorConBarrera,
            new PublicadorEventosComiteSinOperacion(),
            contexto,
            new EnviarEvaluacionDefinitivaCommandValidator(),
            timeProvider);

        var dto = await enviarHandler.HandleAsync(new EnviarEvaluacionDefinitivaCommand(asignacionId));
        return dto.Estado;
    }

    private async Task<(bool Exito, bool ConflictoConcurrencia409)> IntentarRevisionConcurrenteC1Async(
        Guid postulacionId,
        Guid coordinadorId,
        string comentario,
        DateTimeOffset instante,
        TaskCompletionSource senalCargado,
        Task barreraLectura)
    {
        await using var contexto = _fixture.CrearContexto();
        var repo = new ResultadoConsolidadoRepository(contexto);
        var resultado = (await repo.ObtenerParaActualizarPorPostulacionAsync(postulacionId))!;

        senalCargado.TrySetResult();
        await barreraLectura.WaitAsync(TimeSpan.FromSeconds(10));

        resultado.MarcarDiscrepanciaRevisada(comentario, instante, coordinadorId);

        try
        {
            await contexto.GuardarCambiosAsync();
            return (true, false);
        }
        catch (ExcepcionConflictoConcurrencia ex) when (ex.EstadoHttp == 409 && ex.Codigo == ExcepcionConflictoConcurrencia.CodigoError)
        {
            return (false, true);
        }
    }

    private static GuardarBorradorEvaluacionCommandHandler CrearGuardarBorradorHandler(
        PostulacionesDbContext contexto,
        Guid usuarioEvaluadorId,
        TimeProvider timeProvider)
        => new(
            new UsuarioActualFijo(usuarioEvaluadorId),
            new ConsultaAsignacionParaEvaluacionRepository(contexto),
            new ConvocatoriaEvaluacionAbiertaFija(timeProvider),
            new ComiteEvaluadorRepository(contexto),
            new ConsultaRubricaParaEvaluacionRepository(contexto),
            new EvaluacionRepository(contexto),
            new BloqueadorRubricaEvaluacionAdapter(new RubricaRepository(contexto), timeProvider),
            contexto,
            new GuardarBorradorEvaluacionCommandValidator(),
            timeProvider);

    private static EnviarEvaluacionDefinitivaCommandHandler CrearEnviarDefinitivaConConsolidacionRealHandler(
        PostulacionesDbContext contexto,
        Guid usuarioEvaluadorId,
        TimeProvider timeProvider)
    {
        var consolidarHandler = new ConsolidarPostulacionCommandHandler(
            new UsuarioActualFijo(usuarioEvaluadorId),
            new ResultadoConsolidadoRepository(contexto),
            new ConsultaDatosConsolidacionRepository(contexto),
            new ProveedorParametrosConsolidacionConfigurado(Options.Create(new ConsolidacionOptions())),
            contexto,
            new ConsolidarPostulacionCommandValidator(),
            timeProvider);

        return new EnviarEvaluacionDefinitivaCommandHandler(
            new UsuarioActualFijo(usuarioEvaluadorId),
            new ConsultaAsignacionParaEvaluacionRepository(contexto),
            new ConvocatoriaEvaluacionAbiertaFija(timeProvider),
            new EvaluacionRepository(contexto),
            new ComiteEvaluadorRepository(contexto),
            new ConsultaRubricaParaEvaluacionRepository(contexto),
            new BloqueadorRubricaEvaluacionAdapter(new RubricaRepository(contexto), timeProvider),
            new ConsolidadorPostulacionEvaluacionAdapter(consolidarHandler),
            new PublicadorEventosComiteSinOperacion(),
            contexto,
            new EnviarEvaluacionDefinitivaCommandValidator(),
            timeProvider);
    }

    private static AutorizarExcepcionEvaluadorUnicoCommandHandler CrearAutorizarExcepcionHandler(
        PostulacionesDbContext contexto,
        Guid coordinadorId,
        TimeProvider timeProvider)
    {
        var consolidarHandler = new ConsolidarPostulacionCommandHandler(
            new UsuarioActualFijo(coordinadorId),
            new ResultadoConsolidadoRepository(contexto),
            new ConsultaDatosConsolidacionRepository(contexto),
            new ProveedorParametrosConsolidacionConfigurado(Options.Create(new ConsolidacionOptions())),
            contexto,
            new ConsolidarPostulacionCommandValidator(),
            timeProvider);

        return new AutorizarExcepcionEvaluadorUnicoCommandHandler(
            new UsuarioActualFijo(coordinadorId),
            new PostulacionRepository(contexto),
            new ExcepcionEvaluadorUnicoRepository(contexto),
            new AsignacionEvaluacionRepository(contexto),
            new ConsolidadorPostulacionEvaluacionAdapter(consolidarHandler),
            new VerificadorConflictoInteresDecisor(contexto),
            contexto,
            new AutorizarExcepcionEvaluadorUnicoCommandValidator(),
            timeProvider);
    }

    private sealed class ConsolidadorConBarreraPrevia(
        IConsolidadorPostulacionEvaluacion interno,
        TaskCompletionSource listoPropio,
        Task barrera) : IConsolidadorPostulacionEvaluacion
    {
        public async Task IntentarConsolidarAutomaticamenteAsync(
            Guid postulacionId,
            CancellationToken cancellationToken = default)
        {
            listoPropio.TrySetResult();
            await barrera.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken);
            await interno.IntentarConsolidarAutomaticamenteAsync(postulacionId, cancellationToken);
        }
    }

    private sealed class UnitOfWorkConBarreraPrimeraLlamada(
        IUnitOfWork interno,
        TaskCompletionSource listoPropio,
        Task barrera) : IUnitOfWork
    {
        private int _llamadas;

        public async Task<int> GuardarCambiosAsync(CancellationToken cancellationToken = default)
        {
            if (Interlocked.Increment(ref _llamadas) == 1)
            {
                listoPropio.TrySetResult();
                await barrera.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken);
            }

            return await interno.GuardarCambiosAsync(cancellationToken);
        }
    }

    private sealed class ConvocatoriaEvaluacionAbiertaFija(TimeProvider timeProvider) : IConvocatoriaEvaluacionClient
    {
        public Task<VentanaRevisionConvocatoria?> ObtenerVentanaRevisionAsync(
            Guid convocatoriaId,
            CancellationToken cancellationToken = default)
        {
            var ahora = timeProvider.GetUtcNow();
            return Task.FromResult<VentanaRevisionConvocatoria?>(
                new VentanaRevisionConvocatoria(
                    convocatoriaId,
                    EstadoConvocatoriaExterna.Publicada,
                    ahora.AddDays(-10),
                    ahora.AddDays(30)));
        }
    }

    private sealed class UsuarioActualFijo(Guid usuarioId) : IUsuarioActual
    {
        public Guid UsuarioId { get; } = usuarioId;

        public bool EstaAutenticado => true;
    }
}
