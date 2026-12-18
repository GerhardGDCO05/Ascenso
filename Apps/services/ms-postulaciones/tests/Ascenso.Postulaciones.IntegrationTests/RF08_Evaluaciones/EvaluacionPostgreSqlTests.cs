using Ascenso.Postulaciones.Application.Consolidacion.Comandos.ConsolidarPostulacion;
using Ascenso.Postulaciones.Application.Consolidacion.Interfaces;
using Ascenso.Postulaciones.Application.Consolidacion.Servicios;
using Ascenso.Postulaciones.Application.Evaluaciones.Comandos.EnviarEvaluacionDefinitiva;
using Ascenso.Postulaciones.Application.Evaluaciones.Comandos.GuardarBorradorEvaluacion;
using Ascenso.Postulaciones.Application.Evaluaciones.Interfaces;
using Ascenso.Postulaciones.Application.Evaluaciones.Servicios;
using Ascenso.Postulaciones.Application.IntegracionEventos;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Domain.Asignaciones.Agregados;
using Ascenso.Postulaciones.Domain.Comites.Agregados;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Evaluaciones.Agregados;
using Ascenso.Postulaciones.Domain.Evaluaciones.ObjetosValor;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Rubricas.Agregados;
using Ascenso.Postulaciones.Domain.Rubricas.Entidades;
using Ascenso.Postulaciones.Infrastructure.Adapters;
using Ascenso.Postulaciones.Infrastructure.Persistence;
using Ascenso.Postulaciones.Infrastructure.Persistence.Repositorios;
using Ascenso.Postulaciones.IntegrationTests.Compartido;
using Ascenso.Postulaciones.IntegrationTests.Persistencia;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;
using NSubstitute;

namespace Ascenso.Postulaciones.IntegrationTests.RF08_Evaluaciones;

// RF-08 (HU 8.1 y HU 8.2): Persistencia real en PostgreSQL (Testcontainers), repositorios de evaluación y coevaluadores, CHECK/UK/FK, concurrencia C1/C5, bloqueo atómico y disparo de consolidación RF-09.
[Collection(ColeccionPostgreSql.Nombre)]
public sealed class EvaluacionPostgreSqlTests
{
    private static readonly DateTimeOffset _fechaBaseUtc = new(2026, 11, 25, 12, 0, 0, TimeSpan.Zero);

    private readonly PostgreSqlFixture _fixture;

    public EvaluacionPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    // HU 8.1 (RF-08 / RN-POS-06): El ciclo completo persiste borrador, bloquea rúbrica, actualiza criterios con huérfano, envía definitiva y consulta por evaluador y postulación.
    [Fact]
    public async Task CicloVidaEvaluacion_GuardarActualizarEnviarYConsultar_PersisteEstadoFinalEnPostgreSql()
    {
        // Arrange
        var (
            rubrica,
            criterio1,
            criterio2,
            criterio3,
            _,
            asignacion1,
            asignacion2,
            evaluador1Id,
            evaluador2Id,
            postulacionId) = await SembrarEscenarioAsync();

        var instanteBorrador1 = new DateTimeOffset(2026, 11, 25, 15, 30, 0, TimeSpan.FromHours(-4));
        var instanteBorrador2 = instanteBorrador1.AddMinutes(20);
        var instanteBorrador3 = instanteBorrador2.AddMinutes(10);
        var instanteEnvio = instanteBorrador3.AddMinutes(5);
        Guid evaluacionId;
        Guid calificacionC2EliminadaId;

        // Act
        await using (var contextoBorrador1 = _fixture.CrearContexto())
        {
            var handler = CrearGuardarBorradorHandler(
                contextoBorrador1,
                evaluador1Id,
                new FakeTimeProvider(instanteBorrador1));

            var resultado = await handler.HandleAsync(new GuardarBorradorEvaluacionCommand(
                asignacion1.Id,
                [
                    new DatosCalificacionCriterioCommand(criterio1.Id, 15.25m, "Promedio inicial"),
                    new DatosCalificacionCriterioCommand(criterio2.Id, 8.50m, null)
                ],
                "Comentarios iniciales del borrador"));

            resultado.EsCreacion.Should().BeTrue();
            resultado.Evaluacion.Estado.Should().Be("BORRADOR");
            evaluacionId = resultado.Evaluacion.Id;
        }

        await using (var contextoVerificar1 = _fixture.CrearContexto())
        {
            var evaluacionLeida = (await new EvaluacionRepository(contextoVerificar1)
                .ObtenerPorAsignacionAsync(asignacion1.Id))!;
            calificacionC2EliminadaId = evaluacionLeida.Calificaciones
                .Single(c => c.CriterioEvaluacionId == criterio2.Id).Id;

            var asignacionLeida = (await new ConsultaAsignacionParaEvaluacionRepository(contextoVerificar1)
                .ObtenerPorIdAsync(asignacion1.Id))!;
            var rubricaLeida = (await new RubricaRepository(contextoVerificar1)
                .ObtenerPorIdAsync(rubrica.Id))!;

            evaluacionLeida.FechaInicio.Should().Be(instanteBorrador1.ToUniversalTime());
            evaluacionLeida.FechaInicio.Offset.Should().Be(TimeSpan.Zero);
            asignacionLeida.Estado.Should().Be(EstadoAsignacionEvaluacion.EnProgreso);
            rubricaLeida.Estado.Should().Be(EstadoRubrica.Bloqueada);
            rubricaLeida.MotivoBloqueo.Should().Be(MotivoBloqueoRubrica.PrimeraCalificacion);
            rubricaLeida.FechaBloqueo.Should().Be(instanteBorrador1.ToUniversalTime());
            contextoVerificar1.ChangeTracker.Entries().Should().BeEmpty();
        }

        await using (var contextoBorrador2 = _fixture.CrearContexto())
        {
            var handler = CrearGuardarBorradorHandler(
                contextoBorrador2,
                evaluador1Id,
                new FakeTimeProvider(instanteBorrador2));

            var resultado = await handler.HandleAsync(new GuardarBorradorEvaluacionCommand(
                asignacion1.Id,
                [
                    new DatosCalificacionCriterioCommand(criterio1.Id, 18.00m, "Promedio verificado"),
                    new DatosCalificacionCriterioCommand(criterio3.Id, 4.00m, "Liderazgo destacado")
                ],
                "Comentarios actualizados"));

            resultado.EsCreacion.Should().BeFalse();
            resultado.Evaluacion.Version.Should().Be(2);
        }

        await using (var contextoCompletar = _fixture.CrearContexto())
        {
            var guardar1 = CrearGuardarBorradorHandler(
                contextoCompletar,
                evaluador1Id,
                new FakeTimeProvider(instanteBorrador3));
            await guardar1.HandleAsync(new GuardarBorradorEvaluacionCommand(
                asignacion1.Id,
                [
                    new DatosCalificacionCriterioCommand(criterio1.Id, 18.00m, "Promedio verificado"),
                    new DatosCalificacionCriterioCommand(criterio2.Id, 9.00m, "Vulnerabilidad alta"),
                    new DatosCalificacionCriterioCommand(criterio3.Id, 4.00m, "Liderazgo destacado")
                ],
                "Evaluación completa lista para envío"));

            var guardar2 = CrearGuardarBorradorHandler(
                contextoCompletar,
                evaluador2Id,
                new FakeTimeProvider(instanteBorrador3.AddMinutes(1)));
            await guardar2.HandleAsync(new GuardarBorradorEvaluacionCommand(
                asignacion2.Id,
                [new DatosCalificacionCriterioCommand(criterio1.Id, 14.00m, "Borrador evaluador 2")],
                "Borrador en curso evaluador 2"));
        }

        await using (var contextoEnviar = _fixture.CrearContexto())
        {
            var enviarHandler = CrearEnviarDefinitivaHandler(
                contextoEnviar,
                evaluador1Id,
                new FakeTimeProvider(instanteEnvio));

            var dtoEnviada = await enviarHandler.HandleAsync(
                new EnviarEvaluacionDefinitivaCommand(asignacion1.Id));

            dtoEnviada.Estado.Should().Be("ENVIADA_DEFINITIVA");
            dtoEnviada.PuntajeTotalPonderado.Should().Be(85.50m);
        }

        // Assert
        await using var contextoFinal = _fixture.CrearContexto();
        var repoEval = new EvaluacionRepository(contextoFinal);
        var repoAsignacion = new ConsultaAsignacionParaEvaluacionRepository(contextoFinal);
        var repoRubrica = new ConsultaRubricaParaEvaluacionRepository(contextoFinal);

        var evaluacionFinal = (await repoEval.ObtenerPorAsignacionAsync(asignacion1.Id))!;
        evaluacionFinal.Id.Should().Be(evaluacionId);
        evaluacionFinal.Estado.Should().Be(EstadoEvaluacion.EnviadaDefinitiva);
        evaluacionFinal.PuntajeTotalPonderado.Should().Be(85.50m);
        evaluacionFinal.FechaEnvio.Should().Be(instanteEnvio.ToUniversalTime());
        evaluacionFinal.FechaEnvio!.Value.Offset.Should().Be(TimeSpan.Zero);
        evaluacionFinal.Version.Should().Be(4);
        evaluacionFinal.Calificaciones.Should().HaveCount(3);

        var asignacionFinal = (await repoAsignacion.ObtenerPorIdAsync(asignacion1.Id))!;
        asignacionFinal.Estado.Should().Be(EstadoAsignacionEvaluacion.Completada);
        asignacionFinal.Version.Should().Be(3);

        var rubricaConsultada = (await repoRubrica.ObtenerPorProgramaYConvocatoriaAsync(
            rubrica.ProgramaBecaId,
            rubrica.ConvocatoriaId))!;
        rubricaConsultada.Id.Should().Be(rubrica.Id);
        rubricaConsultada.Criterios.Should().HaveCount(3);

        var paginaSinFiltro = await repoEval.ListarPorEvaluadorAsync(evaluador1Id, estado: null, pagina: 1, tamano: 10);
        paginaSinFiltro.Total.Should().Be(1);
        paginaSinFiltro.Items.Should().ContainSingle(e => e.Id == evaluacionId);

        var paginaDefinitivas = await repoEval.ListarPorEvaluadorAsync(
            evaluador1Id,
            EstadoEvaluacion.EnviadaDefinitiva,
            pagina: 1,
            tamano: 10);
        paginaDefinitivas.Total.Should().Be(1);
        paginaDefinitivas.Items.Should().ContainSingle(e => e.Id == evaluacionId);

        var definitivasPostulacion = await repoEval.ListarDefinitivasPorPostulacionAsync(postulacionId);
        definitivasPostulacion.Should().ContainSingle();
        definitivasPostulacion[0].Id.Should().Be(evaluacionId);
        definitivasPostulacion[0].EvaluadorId.Should().Be(evaluador1Id);

        var c2OriginalSigueEnBd = await contextoFinal.CalificacionesCriterio
            .AnyAsync(c => c.Id == calificacionC2EliminadaId);
        c2OriginalSigueEnBd.Should().BeFalse();
        contextoFinal.ChangeTracker.Entries().Should().BeEmpty();
    }

    // HU 8.1 (RF-08 / RF-09): Al enviar la última evaluación definitiva de la postulación, se dispara y persiste la consolidación automática RF-09.
    [Fact]
    public async Task EnviarEvaluacionDefinitiva_CuandoTodosLosEvaluadoresCompletan_DisparaYPersisteConsolidacionRf09()
    {
        // Arrange
        var (
            _,
            criterio1,
            criterio2,
            criterio3,
            _,
            asignacion1,
            asignacion2,
            evaluador1Id,
            evaluador2Id,
            postulacionId) = await SembrarEscenarioAsync();

        var instanteBorradores = _fechaBaseUtc.AddHours(1);
        var instanteEnvio1 = instanteBorradores.AddMinutes(10);
        var instanteEnvio2 = instanteBorradores.AddMinutes(15);

        await using (var contextoBorradores = _fixture.CrearContexto())
        {
            await CrearGuardarBorradorHandler(contextoBorradores, evaluador1Id, new FakeTimeProvider(instanteBorradores))
                .HandleAsync(new GuardarBorradorEvaluacionCommand(
                    asignacion1.Id,
                    [
                        new DatosCalificacionCriterioCommand(criterio1.Id, 18.00m, "E1 C1"),
                        new DatosCalificacionCriterioCommand(criterio2.Id, 9.00m, "E1 C2"),
                        new DatosCalificacionCriterioCommand(criterio3.Id, 4.00m, "E1 C3")
                    ],
                    "Evaluación completa E1"));

            await CrearGuardarBorradorHandler(contextoBorradores, evaluador2Id, new FakeTimeProvider(instanteBorradores.AddMinutes(1)))
                .HandleAsync(new GuardarBorradorEvaluacionCommand(
                    asignacion2.Id,
                    [
                        new DatosCalificacionCriterioCommand(criterio1.Id, 20.00m, "E2 C1"),
                        new DatosCalificacionCriterioCommand(criterio2.Id, 9.50m, "E2 C2"),
                        new DatosCalificacionCriterioCommand(criterio3.Id, 4.00m, "E2 C3")
                    ],
                    "Evaluación completa E2"));
        }

        // Act
        await using (var contextoEnvio1 = _fixture.CrearContexto())
        {
            var handler1 = CrearEnviarDefinitivaHandler(
                contextoEnvio1,
                evaluador1Id,
                new FakeTimeProvider(instanteEnvio1),
                usarConsolidadorReal: true);
            await handler1.HandleAsync(new EnviarEvaluacionDefinitivaCommand(asignacion1.Id));
        }

        bool existeTrasPrimero;
        await using (var contextoIntermedio = _fixture.CrearContexto())
        {
            existeTrasPrimero = await contextoIntermedio.ResultadosConsolidadosRanking
                .AnyAsync(r => r.PostulacionId == postulacionId);
        }

        await using (var contextoEnvio2 = _fixture.CrearContexto())
        {
            var handler2 = CrearEnviarDefinitivaHandler(
                contextoEnvio2,
                evaluador2Id,
                new FakeTimeProvider(instanteEnvio2),
                usarConsolidadorReal: true);
            await handler2.HandleAsync(new EnviarEvaluacionDefinitivaCommand(asignacion2.Id));
        }

        // Assert
        existeTrasPrimero.Should().BeFalse();

        await using var contextoFinal = _fixture.CrearContexto();
        var consolidado = await contextoFinal.ResultadosConsolidadosRanking
            .AsNoTracking()
            .SingleOrDefaultAsync(r => r.PostulacionId == postulacionId);

        consolidado.Should().NotBeNull();
        consolidado!.PostulacionId.Should().Be(postulacionId);
        consolidado.CantidadEvaluacionesValidas.Should().Be(2);
        consolidado.PuntajeConsolidado.Should().Be(88.25m);
    }

    // HU 8.1 (RF-08 / RN-POS-05): Si falla el bloqueo PRIMERA_CALIFICACION dentro de la transacción, se hace rollback completo de evaluación y asignación.
    [Fact]
    public async Task GuardarBorrador_CuandoFallaBloqueoAtomicoDeRubrica_RevierteEvaluacionYAsignacionEnPostgreSql()
    {
        // Arrange
        var (
            rubrica,
            criterio1,
            _,
            _,
            _,
            asignacion1,
            _,
            evaluador1Id,
            _,
            _) = await SembrarEscenarioAsync();

        var bloqueadorFallido = Substitute.For<IBloqueadorRubricaEvaluacion>();
        bloqueadorFallido
            .BloquearPorPrimeraCalificacionAsync(rubrica.Id, Arg.Any<CancellationToken>())
            .Returns<Task>(_ => throw new InvalidOperationException("Fallo simulado durante bloqueo atómico"));

        await using var contexto = _fixture.CrearContexto();
        var handler = CrearGuardarBorradorHandler(
            contexto,
            evaluador1Id,
            new FakeTimeProvider(_fechaBaseUtc.AddMinutes(30)),
            bloqueadorPersonalizado: bloqueadorFallido);

        // Act
        var accion = () => handler.HandleAsync(new GuardarBorradorEvaluacionCommand(
            asignacion1.Id,
            [new DatosCalificacionCriterioCommand(criterio1.Id, 16.00m, "No debe persistir")],
            "Debe revertirse"));

        // Assert
        await accion.Should().ThrowAsync<InvalidOperationException>();

        await using var contextoVerificacion = _fixture.CrearContexto();
        var evaluacionPersistida = await new EvaluacionRepository(contextoVerificacion)
            .ObtenerPorAsignacionAsync(asignacion1.Id);
        var asignacionPersistida = (await new ConsultaAsignacionParaEvaluacionRepository(contextoVerificacion)
            .ObtenerPorIdAsync(asignacion1.Id))!;
        var rubricaPersistida = (await new RubricaRepository(contextoVerificacion)
            .ObtenerPorIdAsync(rubrica.Id))!;

        evaluacionPersistida.Should().BeNull();
        asignacionPersistida.Estado.Should().Be(EstadoAsignacionEvaluacion.Pendiente);
        rubricaPersistida.Estado.Should().Be(EstadoRubrica.Publicada);
    }

    // HU 8.2 (RF-08 / RN-POS-06): Consulta de asignación vigente devuelve Pendiente/EnProgreso/Completada y null para ReasignadaPorConflicto o no asignado.
    [Fact]
    public async Task ObtenerAsignacionVigenteEvaluador_SegunEstadoDeAsignacion_RetornaSoloVigentesConAsNoTracking()
    {
        // Arrange
        var programaBecaId = UuidV7.Nuevo();
        var convocatoriaId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();

        var evaluadorPendienteId = UuidV7.Nuevo();
        var evaluadorEnProgresoId = UuidV7.Nuevo();
        var evaluadorCompletadaId = UuidV7.Nuevo();
        var evaluadorReasignadoId = UuidV7.Nuevo();
        var evaluadorNoAsignadoId = UuidV7.Nuevo();

        var comite = ComiteEvaluador.Crear(
            programaBecaId,
            convocatoriaId,
            "Comité Coevaluadores Asignaciones",
            evaluadorPendienteId,
            _fechaBaseUtc,
            coordinadorId);
        var miembroPendiente = comite.Miembros.Single();
        var miembroEnProgreso = comite.AgregarMiembro(evaluadorEnProgresoId, TipoEvaluador.Externo, _fechaBaseUtc.AddMinutes(1), coordinadorId);
        var miembroCompletada = comite.AgregarMiembro(evaluadorCompletadaId, TipoEvaluador.Interno, _fechaBaseUtc.AddMinutes(2), coordinadorId);
        var miembroReasignado = comite.AgregarMiembro(evaluadorReasignadoId, TipoEvaluador.Externo, _fechaBaseUtc.AddMinutes(3), coordinadorId);

        var asignacionPendiente = AsignacionEvaluacion.Crear(comite, miembroPendiente.Id, postulacionId, _fechaBaseUtc.AddMinutes(10), _fechaBaseUtc.AddDays(7), coordinadorId);
        var asignacionEnProgreso = AsignacionEvaluacion.Crear(comite, miembroEnProgreso.Id, postulacionId, _fechaBaseUtc.AddMinutes(11), _fechaBaseUtc.AddDays(7), coordinadorId);
        asignacionEnProgreso.IniciarEvaluacion(_fechaBaseUtc.AddMinutes(20), evaluadorEnProgresoId);
        var asignacionCompletada = AsignacionEvaluacion.Crear(comite, miembroCompletada.Id, postulacionId, _fechaBaseUtc.AddMinutes(12), _fechaBaseUtc.AddDays(7), coordinadorId);
        asignacionCompletada.IniciarEvaluacion(_fechaBaseUtc.AddMinutes(21), evaluadorCompletadaId);
        asignacionCompletada.CompletarEvaluacion(_fechaBaseUtc.AddMinutes(25), evaluadorCompletadaId);
        var asignacionReasignada = AsignacionEvaluacion.Crear(comite, miembroReasignado.Id, postulacionId, _fechaBaseUtc.AddMinutes(13), _fechaBaseUtc.AddDays(7), coordinadorId);

        await using (var contextoSemilla = _fixture.CrearContexto())
        {
            contextoSemilla.ComitesEvaluadores.Add(comite);
            contextoSemilla.AsignacionesEvaluacion.AddRange(
                asignacionPendiente,
                asignacionEnProgreso,
                asignacionCompletada,
                asignacionReasignada);
            await contextoSemilla.GuardarCambiosAsync();

            await contextoSemilla.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE postulaciones.asignaciones_evaluacion
                SET estado = 'REASIGNADA_POR_CONFLICTO'
                WHERE id = {asignacionReasignada.Id}
                """);
        }

        // Act
        await using var contextoConsulta = _fixture.CrearContexto();
        var repositorio = new ConsultaEvaluacionesCoevaluadoresRepository(contextoConsulta);
        var leidaPendiente = await repositorio.ObtenerAsignacionVigenteEvaluadorAsync(postulacionId, evaluadorPendienteId);
        var leidaEnProgreso = await repositorio.ObtenerAsignacionVigenteEvaluadorAsync(postulacionId, evaluadorEnProgresoId);
        var leidaCompletada = await repositorio.ObtenerAsignacionVigenteEvaluadorAsync(postulacionId, evaluadorCompletadaId);
        var leidaReasignada = await repositorio.ObtenerAsignacionVigenteEvaluadorAsync(postulacionId, evaluadorReasignadoId);
        var leidaNoAsignada = await repositorio.ObtenerAsignacionVigenteEvaluadorAsync(postulacionId, evaluadorNoAsignadoId);

        // Assert
        leidaPendiente.Should().NotBeNull();
        leidaPendiente!.Estado.Should().Be(EstadoAsignacionEvaluacion.Pendiente);
        leidaEnProgreso.Should().NotBeNull();
        leidaEnProgreso!.Estado.Should().Be(EstadoAsignacionEvaluacion.EnProgreso);
        leidaCompletada.Should().NotBeNull();
        leidaCompletada!.Estado.Should().Be(EstadoAsignacionEvaluacion.Completada);
        leidaReasignada.Should().BeNull();
        leidaNoAsignada.Should().BeNull();
        contextoConsulta.ChangeTracker.Entries().Should().BeEmpty();
    }

    // HU 8.2 (RF-08 / RN-POS-06): ListarDefinitivasDeCoevaluadoresAsync excluye propia, borradores e invalidadas, e incluye calificaciones ordenadas por fecha de envío.
    [Fact]
    public async Task ListarDefinitivasDeCoevaluadores_ConMultiplesEstados_RetornaSoloDefinitivasDeParesOrdenadas()
    {
        // Arrange
        var programaBecaId = UuidV7.Nuevo();
        var convocatoriaId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();

        var solicitanteId = UuidV7.Nuevo();
        var parTardioId = UuidV7.Nuevo();
        var parTempranoId = UuidV7.Nuevo();
        var parBorradorId = UuidV7.Nuevo();
        var parInvalidadoId = UuidV7.Nuevo();

        var rubrica = RubricaEvaluacion.Crear(programaBecaId, convocatoriaId, "Rúbrica Coevaluadores", _fechaBaseUtc, coordinadorId);
        var criterio1 = rubrica.AgregarCriterio("Mérito académico", "Promedio", 60.00m, 0.00m, 20.00m, _fechaBaseUtc.AddMinutes(1), coordinadorId);
        var criterio2 = rubrica.AgregarCriterio("Situación socioeconómica", "Vulnerabilidad", 40.00m, 0.00m, 10.00m, _fechaBaseUtc.AddMinutes(2), coordinadorId);
        rubrica.Publicar(_fechaBaseUtc.AddMinutes(3), coordinadorId);

        var comite = ComiteEvaluador.Crear(programaBecaId, convocatoriaId, "Comité Coevaluadores", solicitanteId, _fechaBaseUtc.AddMinutes(5), coordinadorId);
        var mSolicitante = comite.Miembros.Single();
        var mTardio = comite.AgregarMiembro(parTardioId, TipoEvaluador.Externo, _fechaBaseUtc.AddMinutes(6), coordinadorId);
        var mTemprano = comite.AgregarMiembro(parTempranoId, TipoEvaluador.Interno, _fechaBaseUtc.AddMinutes(7), coordinadorId);
        var mBorrador = comite.AgregarMiembro(parBorradorId, TipoEvaluador.Externo, _fechaBaseUtc.AddMinutes(8), coordinadorId);
        var mInvalidado = comite.AgregarMiembro(parInvalidadoId, TipoEvaluador.Interno, _fechaBaseUtc.AddMinutes(9), coordinadorId);

        var fechaLimite = _fechaBaseUtc.AddDays(10);
        var aSolicitante = AsignacionEvaluacion.Crear(comite, mSolicitante.Id, postulacionId, _fechaBaseUtc.AddMinutes(10), fechaLimite, coordinadorId);
        var aTardio = AsignacionEvaluacion.Crear(comite, mTardio.Id, postulacionId, _fechaBaseUtc.AddMinutes(11), fechaLimite, coordinadorId);
        var aTemprano = AsignacionEvaluacion.Crear(comite, mTemprano.Id, postulacionId, _fechaBaseUtc.AddMinutes(12), fechaLimite, coordinadorId);
        var aBorrador = AsignacionEvaluacion.Crear(comite, mBorrador.Id, postulacionId, _fechaBaseUtc.AddMinutes(13), fechaLimite, coordinadorId);
        var aInvalidado = AsignacionEvaluacion.Crear(comite, mInvalidado.Id, postulacionId, _fechaBaseUtc.AddMinutes(14), fechaLimite, coordinadorId);

        var evalPropia = Evaluacion.CrearBorrador(
            aSolicitante,
            rubrica,
            [new DatosCalificacionCriterio(criterio1.Id, 19.00m, "P1"), new DatosCalificacionCriterio(criterio2.Id, 9.00m, "P2")],
            "Propia",
            _fechaBaseUtc.AddMinutes(20),
            solicitanteId);
        evalPropia.EnviarDefinitiva(rubrica, fechaLimite, _fechaBaseUtc.AddMinutes(25), solicitanteId);

        var fechaEnvioTardio = _fechaBaseUtc.AddMinutes(50);
        var evalTardio = Evaluacion.CrearBorrador(
            aTardio,
            rubrica,
            [new DatosCalificacionCriterio(criterio1.Id, 16.00m, "T1"), new DatosCalificacionCriterio(criterio2.Id, 8.00m, "T2")],
            "Tardío",
            _fechaBaseUtc.AddMinutes(21),
            parTardioId);
        evalTardio.EnviarDefinitiva(rubrica, fechaLimite, fechaEnvioTardio, parTardioId);

        var fechaEnvioTemprano = _fechaBaseUtc.AddMinutes(30);
        var evalTemprano = Evaluacion.CrearBorrador(
            aTemprano,
            rubrica,
            [new DatosCalificacionCriterio(criterio1.Id, 18.00m, "E1"), new DatosCalificacionCriterio(criterio2.Id, 9.50m, "E2")],
            "Temprano",
            _fechaBaseUtc.AddMinutes(22),
            parTempranoId);
        evalTemprano.EnviarDefinitiva(rubrica, fechaLimite, fechaEnvioTemprano, parTempranoId);

        var evalBorrador = Evaluacion.CrearBorrador(
            aBorrador,
            rubrica,
            [new DatosCalificacionCriterio(criterio1.Id, 14.00m, "Borrador")],
            "Borrador",
            _fechaBaseUtc.AddMinutes(23),
            parBorradorId);

        var evalInvalidada = Evaluacion.CrearBorrador(
            aInvalidado,
            rubrica,
            [new DatosCalificacionCriterio(criterio1.Id, 15.00m, "I1"), new DatosCalificacionCriterio(criterio2.Id, 7.00m, "I2")],
            "Invalidada",
            _fechaBaseUtc.AddMinutes(24),
            parInvalidadoId);
        evalInvalidada.EnviarDefinitiva(rubrica, fechaLimite, _fechaBaseUtc.AddMinutes(35), parInvalidadoId);

        await using (var contextoSemilla = _fixture.CrearContexto())
        {
            contextoSemilla.Rubricas.Add(rubrica);
            contextoSemilla.ComitesEvaluadores.Add(comite);
            contextoSemilla.AsignacionesEvaluacion.AddRange(aSolicitante, aTardio, aTemprano, aBorrador, aInvalidado);
            contextoSemilla.Evaluaciones.AddRange(evalPropia, evalTardio, evalTemprano, evalBorrador, evalInvalidada);
            await contextoSemilla.GuardarCambiosAsync();

            await contextoSemilla.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE postulaciones.evaluaciones
                SET estado = 'INVALIDADA_POR_CONFLICTO',
                    motivo_invalidacion = 'Conflicto declarado con postulante'
                WHERE id = {evalInvalidada.Id}
                """);
        }

        // Act
        await using var contextoConsulta = _fixture.CrearContexto();
        var repositorio = new ConsultaEvaluacionesCoevaluadoresRepository(contextoConsulta);
        var resultado = await repositorio.ListarDefinitivasDeCoevaluadoresAsync(postulacionId, solicitanteId);

        // Assert
        resultado.Should().HaveCount(2);
        resultado.Select(e => e.Id).Should().ContainInOrder(evalTemprano.Id, evalTardio.Id);
        resultado[0].FechaEnvio.Should().Be(fechaEnvioTemprano);
        resultado[0].Calificaciones.Should().HaveCount(2);
        resultado[1].FechaEnvio.Should().Be(fechaEnvioTardio);
        resultado[1].Calificaciones.Should().HaveCount(2);
        contextoConsulta.ChangeTracker.Entries().Should().BeEmpty();
    }

    // HU 8.1 (RF-08): Los índices únicos ux_evaluaciones_asignacion_evaluacion y ux_calificaciones_criterio_evaluacion_criterio rechazan duplicados.
    [Fact]
    public async Task IndicesUnicosPersistencia_ConAsignacionOCriterioDuplicado_TraduceORechazaPorUniqueViolation()
    {
        // Arrange
        var (rubrica, criterio1, criterio2, _, _, asignacion1, _, evaluador1Id, _, _) = await SembrarEscenarioAsync();
        var ahora = _fechaBaseUtc.AddMinutes(30);
        Guid calificacion2Id;

        await using (var contextoSemilla = _fixture.CrearContexto())
        {
            var evaluacion = Evaluacion.CrearBorrador(
                asignacion1,
                rubrica,
                [
                    new DatosCalificacionCriterio(criterio1.Id, 16.00m, "C1"),
                    new DatosCalificacionCriterio(criterio2.Id, 8.00m, "C2")
                ],
                "Comentarios",
                ahora,
                evaluador1Id);
            calificacion2Id = evaluacion.Calificaciones.Single(c => c.CriterioEvaluacionId == criterio2.Id).Id;
            contextoSemilla.Evaluaciones.Add(evaluacion);
            await contextoSemilla.GuardarCambiosAsync();
        }

        // Act
        await using var contextoDuplicada = _fixture.CrearContexto();
        contextoDuplicada.Evaluaciones.Add(Evaluacion.CrearBorrador(
            asignacion1,
            rubrica,
            [new DatosCalificacionCriterio(criterio1.Id, 12.00m, null)],
            null,
            ahora.AddMinutes(1),
            evaluador1Id));
        var guardarEvaluacionDuplicada = () => contextoDuplicada.GuardarCambiosAsync();

        await using var contextoSql = _fixture.CrearContexto();
        var duplicarCriterioSql = () => contextoSql.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE postulaciones.calificaciones_criterio
            SET criterio_evaluacion_id = {criterio1.Id}
            WHERE id = {calificacion2Id}
            """);

        // Assert
        var exDuplicada = (await guardarEvaluacionDuplicada.Should().ThrowAsync<EvaluacionDuplicadaException>()).Which;
        exDuplicada.Codigo.Should().Be(EvaluacionDuplicadaException.CodigoError);
        exDuplicada.EstadoHttp.Should().Be(409);

        var exCriterio = (await duplicarCriterioSql.Should().ThrowAsync<PostgresException>()).Which;
        exCriterio.SqlState.Should().Be(PostgresErrorCodes.UniqueViolation);
        exCriterio.ConstraintName.Should().Be("ux_calificaciones_criterio_evaluacion_criterio");
    }

    // HU 8.1 (RF-08): Las restricciones CHECK de evaluaciones rechazan estados, rangos, coherencia de envío y comentarios en blanco.
    [Theory]
    [MemberData(nameof(ViolacionesCheckEvaluaciones))]
    public async Task RestriccionesCheckEvaluacion_ConDatosIncoherentes_RechazaPorCheckViolation(
        string estadoSql,
        DateTimeOffset? fechaEnvioSql,
        decimal? puntajeTotalSql,
        string? motivoInvalidacionSql,
        string? comentariosGeneralesSql,
        string[] constraintsEsperadas)
    {
        // Arrange
        var (rubrica, criterio1, _, _, _, asignacion1, _, evaluador1Id, _, _) = await SembrarEscenarioAsync();
        var evaluacion = Evaluacion.CrearBorrador(
            asignacion1,
            rubrica,
            [new DatosCalificacionCriterio(criterio1.Id, 16.00m, "C1")],
            "Comentario válido",
            _fechaBaseUtc.AddMinutes(30),
            evaluador1Id);

        await using var contexto = _fixture.CrearContexto();
        contexto.Evaluaciones.Add(evaluacion);
        await contexto.GuardarCambiosAsync();

        // Act
        var accionSql = () => contexto.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE postulaciones.evaluaciones
            SET estado = {estadoSql},
                fecha_envio = {fechaEnvioSql},
                puntaje_total_ponderado = {puntajeTotalSql},
                motivo_invalidacion = {motivoInvalidacionSql},
                comentarios_generales = {comentariosGeneralesSql}
            WHERE id = {evaluacion.Id}
            """);

        // Assert
        var pgEx = (await accionSql.Should().ThrowAsync<PostgresException>()).Which;
        pgEx.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
        pgEx.ConstraintName.Should().BeOneOf(constraintsEsperadas);
    }

    // HU 8.1 (RF-08): Las restricciones CHECK de calificaciones_criterio rechazan puntajes fuera de [0, 1000] y comentarios en blanco.
    [Theory]
    [InlineData(-0.01, "Válido", "ck_calificaciones_criterio_puntaje_rango")]
    [InlineData(1000.01, "Válido", "ck_calificaciones_criterio_puntaje_rango")]
    [InlineData(15.00, "   ", "ck_calificaciones_criterio_comentario_no_vacio")]
    public async Task RestriccionesCheckCalificacionCriterio_ConDatosInvalidos_RechazaPorCheckViolation(
        decimal puntajeSql,
        string comentarioSql,
        string constraintEsperada)
    {
        // Arrange
        var (rubrica, criterio1, _, _, _, asignacion1, _, evaluador1Id, _, _) = await SembrarEscenarioAsync();
        var evaluacion = Evaluacion.CrearBorrador(
            asignacion1,
            rubrica,
            [new DatosCalificacionCriterio(criterio1.Id, 16.00m, "C1")],
            "Comentario",
            _fechaBaseUtc.AddMinutes(30),
            evaluador1Id);
        var calificacionId = evaluacion.Calificaciones.Single().Id;

        await using var contexto = _fixture.CrearContexto();
        contexto.Evaluaciones.Add(evaluacion);
        await contexto.GuardarCambiosAsync();

        // Act
        var accionSql = () => contexto.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE postulaciones.calificaciones_criterio
            SET puntaje_asignado = {puntajeSql},
                comentario = {comentarioSql}
            WHERE id = {calificacionId}
            """);

        // Assert
        var pgEx = (await accionSql.Should().ThrowAsync<PostgresException>()).Which;
        pgEx.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
        pgEx.ConstraintName.Should().Be(constraintEsperada);
    }

    // HU 8.1 (RF-08): Las FK RESTRICT impiden borrar asignación, rúbrica o criterio referenciados por una evaluación.
    [Fact]
    public async Task IntegridadReferencial_AlIntentarBorrarAsignacionRubricaOCriterioReferenciados_RechazaPorFkRestrict()
    {
        // Arrange
        var (rubrica, criterio1, _, _, _, asignacion1, _, evaluador1Id, _, _) = await SembrarEscenarioAsync();
        var evaluacion = Evaluacion.CrearBorrador(
            asignacion1,
            rubrica,
            [new DatosCalificacionCriterio(criterio1.Id, 16.00m, "C1")],
            "Comentario",
            _fechaBaseUtc.AddMinutes(30),
            evaluador1Id);

        await using var contexto = _fixture.CrearContexto();
        contexto.Evaluaciones.Add(evaluacion);
        await contexto.GuardarCambiosAsync();

        // Act
        var borrarAsignacion = () => contexto.Database.ExecuteSqlInterpolatedAsync(
            $"DELETE FROM postulaciones.asignaciones_evaluacion WHERE id = {asignacion1.Id}");
        var borrarRubrica = () => contexto.Database.ExecuteSqlInterpolatedAsync(
            $"DELETE FROM postulaciones.rubricas WHERE id = {rubrica.Id}");
        var borrarCriterio = () => contexto.Database.ExecuteSqlInterpolatedAsync(
            $"DELETE FROM postulaciones.criterios_evaluacion WHERE id = {criterio1.Id}");

        // Assert
        var exAsignacion = (await borrarAsignacion.Should().ThrowAsync<PostgresException>()).Which;
        exAsignacion.SqlState.Should().Be(PostgresErrorCodes.ForeignKeyViolation);
        exAsignacion.ConstraintName.Should().Be("fk_evaluaciones_asignaciones_evaluacion");

        var exRubrica = (await borrarRubrica.Should().ThrowAsync<PostgresException>()).Which;
        exRubrica.SqlState.Should().Be(PostgresErrorCodes.ForeignKeyViolation);
        exRubrica.ConstraintName.Should().Be("fk_evaluaciones_rubricas");

        var exCriterio = (await borrarCriterio.Should().ThrowAsync<PostgresException>()).Which;
        exCriterio.SqlState.Should().Be(PostgresErrorCodes.ForeignKeyViolation);
        exCriterio.ConstraintName.Should().Be("fk_calificaciones_criterio_criterios_evaluacion");
    }

    // HU 8.1 (RF-08 / C5): Dos evaluadores califican la misma postulación en simultáneo; ambos borradores se guardan y la rúbrica se bloquea exactamente una vez.
    [Fact]
    public async Task GuardarBorradorConcurrente_DosEvaluadoresSimultaneosC5_PersisteAmbosYBloqueaRubricaUnaSolaVez()
    {
        // Arrange
        var (
            rubrica,
            criterio1,
            criterio2,
            _,
            _,
            asignacion1,
            asignacion2,
            evaluador1Id,
            evaluador2Id,
            _) = await SembrarEscenarioAsync();

        var versionRubricaPublicada = rubrica.Version;
        var instanteE1 = _fechaBaseUtc.AddHours(1);
        var instanteE2 = _fechaBaseUtc.AddHours(1).AddSeconds(2);

        var listo1 = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var listo2 = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var barrera = Task.WhenAll(listo1.Task, listo2.Task);

        await using var contexto1 = _fixture.CrearContexto();
        await using var contexto2 = _fixture.CrearContexto();

        var handler1 = CrearGuardarBorradorHandler(
            contexto1,
            evaluador1Id,
            new FakeTimeProvider(instanteE1),
            unitOfWorkPersonalizado: new UnitOfWorkConBarreraPrimeraLlamada(contexto1, listo1, barrera));
        var handler2 = CrearGuardarBorradorHandler(
            contexto2,
            evaluador2Id,
            new FakeTimeProvider(instanteE2),
            unitOfWorkPersonalizado: new UnitOfWorkConBarreraPrimeraLlamada(contexto2, listo2, barrera));

        // Act
        var resultados = await Task.WhenAll(
            Task.Run(() => handler1.HandleAsync(new GuardarBorradorEvaluacionCommand(
                asignacion1.Id,
                [new DatosCalificacionCriterioCommand(criterio1.Id, 17.50m, "Calificación E1")],
                "Borrador Evaluador 1"))),
            Task.Run(() => handler2.HandleAsync(new GuardarBorradorEvaluacionCommand(
                asignacion2.Id,
                [new DatosCalificacionCriterioCommand(criterio2.Id, 9.25m, "Calificación E2")],
                "Borrador Evaluador 2"))));

        // Assert
        resultados.Should().HaveCount(2);
        resultados[0].EsCreacion.Should().BeTrue();
        resultados[1].EsCreacion.Should().BeTrue();

        await using var contextoVerificacion = _fixture.CrearContexto();
        var repoEval = new EvaluacionRepository(contextoVerificacion);
        var repoAsignacion = new ConsultaAsignacionParaEvaluacionRepository(contextoVerificacion);
        var repoRubrica = new RubricaRepository(contextoVerificacion);

        var eval1 = await repoEval.ObtenerPorAsignacionAsync(asignacion1.Id);
        var eval2 = await repoEval.ObtenerPorAsignacionAsync(asignacion2.Id);
        eval1.Should().NotBeNull();
        eval2.Should().NotBeNull();
        eval1!.Id.Should().NotBe(eval2!.Id);

        (await repoAsignacion.ObtenerPorIdAsync(asignacion1.Id))!.Estado.Should().Be(EstadoAsignacionEvaluacion.EnProgreso);
        (await repoAsignacion.ObtenerPorIdAsync(asignacion2.Id))!.Estado.Should().Be(EstadoAsignacionEvaluacion.EnProgreso);

        var rubricaFinal = (await repoRubrica.ObtenerPorIdAsync(rubrica.Id))!;
        rubricaFinal.Estado.Should().Be(EstadoRubrica.Bloqueada);
        rubricaFinal.MotivoBloqueo.Should().Be(MotivoBloqueoRubrica.PrimeraCalificacion);
        rubricaFinal.Version.Should().Be(versionRubricaPublicada + 1);
    }

    // HU 8.1 (RF-08 / C5): Dos inserciones concurrentes para la misma asignación confirman una y rechazan la otra con 409 EVALUACION_DUPLICADA.
    [Fact]
    public async Task CrearBorradorConcurrente_MismaAsignacionEnParalelo_ConfirmaUnaYRechazaOtraCon409Duplicada()
    {
        // Arrange
        var (rubrica, criterio1, _, _, _, asignacion1, _, evaluador1Id, _, _) = await SembrarEscenarioAsync();
        var ahora = _fechaBaseUtc.AddHours(2);
        var listo1 = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var listo2 = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var barrera = Task.WhenAll(listo1.Task, listo2.Task);

        // Act
        var excepciones = await Task.WhenAll(
            Task.Run(() => IntentarCrearBorradorConcurrenteAsync(asignacion1, rubrica, criterio1.Id, evaluador1Id, ahora, listo1, barrera)),
            Task.Run(() => IntentarCrearBorradorConcurrenteAsync(asignacion1, rubrica, criterio1.Id, evaluador1Id, ahora, listo2, barrera)));

        // Assert
        excepciones.Count(ex => ex is null).Should().Be(1);
        var duplicada = excepciones.Single(ex => ex is not null)
            .Should().BeOfType<EvaluacionDuplicadaException>().Subject;
        duplicada.Codigo.Should().Be(EvaluacionDuplicadaException.CodigoError);
        duplicada.EstadoHttp.Should().Be(409);

        await using var contextoFinal = _fixture.CrearContexto();
        var totalPorAsignacion = await contextoFinal.Evaluaciones
            .CountAsync(e => e.AsignacionEvaluacionId == asignacion1.Id);
        totalPorAsignacion.Should().Be(1);
    }

    // HU 8.1 (RF-08 / C1): Dos actualizaciones simultáneas sobre el mismo borrador confirman la primera y rechazan la segunda con 409 conflicto de concurrencia.
    [Fact]
    public async Task ActualizarBorradorConcurrente_MismoBorradorC1_RechazaSegundaEscrituraCon409Concurrencia()
    {
        // Arrange
        var (rubrica, criterio1, criterio2, _, _, asignacion1, _, evaluador1Id, _, _) = await SembrarEscenarioAsync();
        var ahora = _fechaBaseUtc.AddHours(3);

        await using (var contextoInicial = _fixture.CrearContexto())
        {
            var borradorInicial = Evaluacion.CrearBorrador(
                asignacion1,
                rubrica,
                [new DatosCalificacionCriterio(criterio1.Id, 14.00m, "Versión 1")],
                "Borrador v1",
                ahora,
                evaluador1Id);

            contextoInicial.Evaluaciones.Add(borradorInicial);
            await contextoInicial.GuardarCambiosAsync();
        }

        await using var contextoA = _fixture.CrearContexto();
        await using var contextoB = _fixture.CrearContexto();

        var evaluacionA = (await new EvaluacionRepository(contextoA).ObtenerParaActualizarPorAsignacionAsync(asignacion1.Id))!;
        var evaluacionB = (await new EvaluacionRepository(contextoB).ObtenerParaActualizarPorAsignacionAsync(asignacion1.Id))!;
        var rubricaA = (await new ConsultaRubricaParaEvaluacionRepository(contextoA)
            .ObtenerPorProgramaYConvocatoriaAsync(rubrica.ProgramaBecaId, rubrica.ConvocatoriaId))!;
        var rubricaB = (await new ConsultaRubricaParaEvaluacionRepository(contextoB)
            .ObtenerPorProgramaYConvocatoriaAsync(rubrica.ProgramaBecaId, rubrica.ConvocatoriaId))!;

        evaluacionA.ActualizarBorrador(
            rubricaA,
            [new DatosCalificacionCriterio(criterio1.Id, 18.00m, "Actualización A")],
            "Ganadora A",
            asignacion1.FechaLimiteEvaluacion,
            ahora.AddMinutes(5),
            evaluador1Id);

        evaluacionB.ActualizarBorrador(
            rubricaB,
            [
                new DatosCalificacionCriterio(criterio1.Id, 16.00m, "Actualización B"),
                new DatosCalificacionCriterio(criterio2.Id, 7.00m, "Nuevo en B")
            ],
            "Perdedora B",
            asignacion1.FechaLimiteEvaluacion,
            ahora.AddMinutes(6),
            evaluador1Id);

        // Act
        await contextoA.GuardarCambiosAsync();
        var guardarB = () => contextoB.GuardarCambiosAsync();

        // Assert
        var exConcurrencia = (await guardarB.Should().ThrowAsync<ExcepcionConflictoConcurrencia>()).Which;
        exConcurrencia.EstadoHttp.Should().Be(409);

        await using var contextoVerificar = _fixture.CrearContexto();
        var evaluacionPersistida = (await new EvaluacionRepository(contextoVerificar)
            .ObtenerPorAsignacionAsync(asignacion1.Id))!;
        evaluacionPersistida.Version.Should().Be(2);
        evaluacionPersistida.ComentariosGenerales.Should().Be("Ganadora A");
        evaluacionPersistida.Calificaciones.Should().ContainSingle();
        evaluacionPersistida.Calificaciones.Single().PuntajeAsignado.Should().Be(18.00m);
    }

    // HU 8.1 y HU 8.2 (RF-08): Los repositorios de RF-08 rechazan contexto nulo y parámetros vacíos o fuera de rango.
    [Fact]
    public async Task GuardasRepositoriosRf08_ConContextoNuloOParametrosInvalidos_LanzanExcepcionesDeArgumento()
    {
        // Arrange
        await using var contexto = _fixture.CrearContexto();
        var repoEval = new EvaluacionRepository(contexto);
        var repoAsignacion = new ConsultaAsignacionParaEvaluacionRepository(contexto);
        var repoRubrica = new ConsultaRubricaParaEvaluacionRepository(contexto);
        var repoCoevaluadores = new ConsultaEvaluacionesCoevaluadoresRepository(contexto);

        // Act
        var ctorEvalNulo = () => new EvaluacionRepository(null!);
        var ctorAsignacionNulo = () => new ConsultaAsignacionParaEvaluacionRepository(null!);
        var ctorRubricaNulo = () => new ConsultaRubricaParaEvaluacionRepository(null!);
        var ctorCoevalNulo = () => new ConsultaEvaluacionesCoevaluadoresRepository(null!);

        // Assert
        ctorEvalNulo.Should().Throw<ArgumentNullException>();
        ctorAsignacionNulo.Should().Throw<ArgumentNullException>();
        ctorRubricaNulo.Should().Throw<ArgumentNullException>();
        ctorCoevalNulo.Should().Throw<ArgumentNullException>();

        await FluentActions.Awaiting(() => repoEval.ObtenerPorAsignacionAsync(Guid.Empty)).Should().ThrowAsync<ArgumentException>();
        await FluentActions.Awaiting(() => repoEval.ObtenerParaActualizarPorAsignacionAsync(Guid.Empty)).Should().ThrowAsync<ArgumentException>();
        await FluentActions.Awaiting(() => repoEval.ListarPorEvaluadorAsync(Guid.Empty, null, 1, 10)).Should().ThrowAsync<ArgumentException>();
        await FluentActions.Awaiting(() => repoEval.ListarPorEvaluadorAsync(UuidV7.Nuevo(), (EstadoEvaluacion)999, 1, 10)).Should().ThrowAsync<ArgumentException>();
        await FluentActions.Awaiting(() => repoEval.ListarPorEvaluadorAsync(UuidV7.Nuevo(), null, 0, 10)).Should().ThrowAsync<ArgumentOutOfRangeException>();
        await FluentActions.Awaiting(() => repoEval.ListarPorEvaluadorAsync(UuidV7.Nuevo(), null, 1, 0)).Should().ThrowAsync<ArgumentOutOfRangeException>();
        await FluentActions.Awaiting(() => repoEval.ListarPorEvaluadorAsync(UuidV7.Nuevo(), null, 1, 101)).Should().ThrowAsync<ArgumentOutOfRangeException>();
        await FluentActions.Awaiting(() => repoEval.ListarDefinitivasPorPostulacionAsync(Guid.Empty)).Should().ThrowAsync<ArgumentException>();
        await FluentActions.Awaiting(() => repoEval.AgregarAsync(null!)).Should().ThrowAsync<ArgumentNullException>();

        await FluentActions.Awaiting(() => repoAsignacion.ObtenerPorIdAsync(Guid.Empty)).Should().ThrowAsync<ArgumentException>();
        await FluentActions.Awaiting(() => repoAsignacion.ObtenerParaActualizarPorIdAsync(Guid.Empty)).Should().ThrowAsync<ArgumentException>();

        await FluentActions.Awaiting(() => repoRubrica.ObtenerPorProgramaYConvocatoriaAsync(Guid.Empty, UuidV7.Nuevo())).Should().ThrowAsync<ArgumentException>();
        await FluentActions.Awaiting(() => repoRubrica.ObtenerPorProgramaYConvocatoriaAsync(UuidV7.Nuevo(), Guid.Empty)).Should().ThrowAsync<ArgumentException>();

        await FluentActions.Awaiting(() => repoCoevaluadores.ObtenerAsignacionVigenteEvaluadorAsync(Guid.Empty, UuidV7.Nuevo())).Should().ThrowAsync<ArgumentException>();
        await FluentActions.Awaiting(() => repoCoevaluadores.ObtenerAsignacionVigenteEvaluadorAsync(UuidV7.Nuevo(), Guid.Empty)).Should().ThrowAsync<ArgumentException>();
        await FluentActions.Awaiting(() => repoCoevaluadores.ListarDefinitivasDeCoevaluadoresAsync(Guid.Empty, UuidV7.Nuevo())).Should().ThrowAsync<ArgumentException>();
        await FluentActions.Awaiting(() => repoCoevaluadores.ListarDefinitivasDeCoevaluadoresAsync(UuidV7.Nuevo(), Guid.Empty)).Should().ThrowAsync<ArgumentException>();
    }

    public static TheoryData<string, DateTimeOffset?, decimal?, string?, string?, string[]> ViolacionesCheckEvaluaciones()
        => new()
        {
            { "ANULADA", null, null, null, "Comentario", ["ck_evaluaciones_estado_valido", "ck_evaluaciones_envio_coherente"] },
            { "ENVIADA_DEFINITIVA", _fechaBaseUtc, 100.01m, null, "Comentario", ["ck_evaluaciones_puntaje_total_rango"] },
            { "BORRADOR", null, 80.00m, null, "Comentario", ["ck_evaluaciones_envio_coherente"] },
            { "ENVIADA_DEFINITIVA", null, 80.00m, null, "Comentario", ["ck_evaluaciones_envio_coherente"] },
            { "INVALIDADA_POR_CONFLICTO", null, null, "   ", "Comentario", ["ck_evaluaciones_envio_coherente"] },
            { "BORRADOR", null, null, null, "   ", ["ck_evaluaciones_comentarios_generales_no_vacios"] }
        };

    private async Task<(
        RubricaEvaluacion Rubrica,
        CriterioEvaluacion Criterio1,
        CriterioEvaluacion Criterio2,
        CriterioEvaluacion Criterio3,
        ComiteEvaluador Comite,
        AsignacionEvaluacion Asignacion1,
        AsignacionEvaluacion Asignacion2,
        Guid Evaluador1Id,
        Guid Evaluador2Id,
        Guid PostulacionId)> SembrarEscenarioAsync()
    {
        var programaBecaId = UuidV7.Nuevo();
        var convocatoriaId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var evaluador1Id = UuidV7.Nuevo();
        var evaluador2Id = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();

        var rubrica = RubricaEvaluacion.Crear(
            programaBecaId,
            convocatoriaId,
            "Rúbrica Evaluación PostgreSQL 2026",
            _fechaBaseUtc,
            coordinadorId);
        var criterio1 = rubrica.AgregarCriterio("Promedio académico", "Rendimiento histórico", 40.00m, 0.00m, 20.00m, _fechaBaseUtc.AddMinutes(1), coordinadorId);
        var criterio2 = rubrica.AgregarCriterio("Vulnerabilidad socioeconómica", "Evaluación socioeconómica", 30.00m, 0.00m, 10.00m, _fechaBaseUtc.AddMinutes(2), coordinadorId);
        var criterio3 = rubrica.AgregarCriterio("Liderazgo y compromiso", "Participación comunitaria", 30.00m, 1.00m, 5.00m, _fechaBaseUtc.AddMinutes(3), coordinadorId);
        rubrica.Publicar(_fechaBaseUtc.AddMinutes(4), coordinadorId);

        var comite = ComiteEvaluador.Crear(
            programaBecaId,
            convocatoriaId,
            "Comité Evaluaciones PostgreSQL 2026",
            evaluador1Id,
            _fechaBaseUtc.AddMinutes(5),
            coordinadorId);
        var miembro1 = comite.Miembros.Single();
        var miembro2 = comite.AgregarMiembro(evaluador2Id, TipoEvaluador.Externo, _fechaBaseUtc.AddMinutes(6), coordinadorId);

        var asignacion1 = AsignacionEvaluacion.Crear(comite, miembro1.Id, postulacionId, _fechaBaseUtc.AddMinutes(10), _fechaBaseUtc.AddDays(7), coordinadorId);
        var asignacion2 = AsignacionEvaluacion.Crear(comite, miembro2.Id, postulacionId, _fechaBaseUtc.AddMinutes(11), _fechaBaseUtc.AddDays(7), coordinadorId);

        await using var contextoSemilla = _fixture.CrearContexto();
        contextoSemilla.Rubricas.Add(rubrica);
        contextoSemilla.ComitesEvaluadores.Add(comite);
        contextoSemilla.AsignacionesEvaluacion.AddRange(asignacion1, asignacion2);
        await contextoSemilla.GuardarCambiosAsync();

        return (rubrica, criterio1, criterio2, criterio3, comite, asignacion1, asignacion2, evaluador1Id, evaluador2Id, postulacionId);
    }

    private async Task<Exception?> IntentarCrearBorradorConcurrenteAsync(
        AsignacionEvaluacion asignacion,
        RubricaEvaluacion rubrica,
        Guid criterioId,
        Guid evaluadorId,
        DateTimeOffset ahoraUtc,
        TaskCompletionSource senalPropia,
        Task barrera)
    {
        await using var contexto = _fixture.CrearContexto();
        var repoEvaluacion = new EvaluacionRepository(contexto);
        var borrador = Evaluacion.CrearBorrador(
            asignacion,
            rubrica,
            [new DatosCalificacionCriterio(criterioId, 15.00m, "Intento concurrente")],
            "Carrera misma asignación",
            ahoraUtc,
            evaluadorId);

        await repoEvaluacion.AgregarAsync(borrador);
        senalPropia.TrySetResult();
        await barrera.WaitAsync(TimeSpan.FromSeconds(10));

        try
        {
            await contexto.GuardarCambiosAsync();
            return null;
        }
        catch (Exception ex)
        {
            return ex;
        }
    }

    private static GuardarBorradorEvaluacionCommandHandler CrearGuardarBorradorHandler(
        PostulacionesDbContext contexto,
        Guid usuarioEvaluadorId,
        TimeProvider timeProvider,
        IUnitOfWork? unitOfWorkPersonalizado = null,
        IBloqueadorRubricaEvaluacion? bloqueadorPersonalizado = null)
    {
        var bloqueador = bloqueadorPersonalizado
            ?? new BloqueadorRubricaEvaluacionAdapter(new RubricaRepository(contexto), timeProvider);

        return new GuardarBorradorEvaluacionCommandHandler(
            CrearUsuarioActual(usuarioEvaluadorId),
            new ConsultaAsignacionParaEvaluacionRepository(contexto),
            CrearConvocatoriaAbierta(timeProvider),
            new ComiteEvaluadorRepository(contexto),
            new ConsultaRubricaParaEvaluacionRepository(contexto),
            new EvaluacionRepository(contexto),
            bloqueador,
            unitOfWorkPersonalizado ?? contexto,
            new GuardarBorradorEvaluacionCommandValidator(),
            timeProvider);
    }

    private static EnviarEvaluacionDefinitivaCommandHandler CrearEnviarDefinitivaHandler(
        PostulacionesDbContext contexto,
        Guid usuarioEvaluadorId,
        TimeProvider timeProvider,
        bool usarConsolidadorReal = false)
    {
        var usuario = CrearUsuarioActual(usuarioEvaluadorId);
        var bloqueador = new BloqueadorRubricaEvaluacionAdapter(new RubricaRepository(contexto), timeProvider);
        IConsolidadorPostulacionEvaluacion consolidador = usarConsolidadorReal
            ? new ConsolidadorPostulacionEvaluacionAdapter(
                new ConsolidarPostulacionCommandHandler(
                    usuario,
                    new ResultadoConsolidadoRepository(contexto),
                    new ConsultaDatosConsolidacionRepository(contexto),
                    new ProveedorParametrosConsolidacionConfigurado(Options.Create(new ConsolidacionOptions())),
                    contexto,
                    new ConsolidarPostulacionCommandValidator(),
                    timeProvider))
            : Substitute.For<IConsolidadorPostulacionEvaluacion>();

        return new EnviarEvaluacionDefinitivaCommandHandler(
            usuario,
            new ConsultaAsignacionParaEvaluacionRepository(contexto),
            CrearConvocatoriaAbierta(timeProvider),
            new EvaluacionRepository(contexto),
            new ComiteEvaluadorRepository(contexto),
            new ConsultaRubricaParaEvaluacionRepository(contexto),
            bloqueador,
            consolidador,
            Substitute.For<IPublicadorEventosComite>(),
            contexto,
            new EnviarEvaluacionDefinitivaCommandValidator(),
            timeProvider);
    }

    private static IUsuarioActual CrearUsuarioActual(Guid usuarioId)
    {
        var usuario = Substitute.For<IUsuarioActual>();
        usuario.EstaAutenticado.Returns(true);
        usuario.UsuarioId.Returns(usuarioId);
        return usuario;
    }

    private static IConvocatoriaEvaluacionClient CrearConvocatoriaAbierta(TimeProvider timeProvider)
    {
        var cliente = Substitute.For<IConvocatoriaEvaluacionClient>();
        cliente.ObtenerVentanaRevisionAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(llamada =>
            {
                var ahora = timeProvider.GetUtcNow();
                return new VentanaRevisionConvocatoria(
                    llamada.ArgAt<Guid>(0),
                    EstadoConvocatoriaExterna.Publicada,
                    ahora.AddDays(-10),
                    ahora.AddDays(30));
            });
        return cliente;
    }

    private sealed class UnitOfWorkConBarreraPrimeraLlamada : IUnitOfWork
    {
        private readonly IUnitOfWork _interno;
        private readonly TaskCompletionSource _listoPropio;
        private readonly Task _barrera;
        private int _llamadas;

        public UnitOfWorkConBarreraPrimeraLlamada(
            IUnitOfWork interno,
            TaskCompletionSource listoPropio,
            Task barrera)
        {
            _interno = interno;
            _listoPropio = listoPropio;
            _barrera = barrera;
        }

        public async Task<int> GuardarCambiosAsync(CancellationToken cancellationToken = default)
        {
            if (Interlocked.Increment(ref _llamadas) == 1)
            {
                _listoPropio.TrySetResult();
                await _barrera.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken);
            }

            return await _interno.GuardarCambiosAsync(cancellationToken);
        }

        public Task EjecutarEnTransaccionAsync(
            Func<CancellationToken, Task> operacion,
            CancellationToken cancellationToken = default)
            => _interno.EjecutarEnTransaccionAsync(operacion, cancellationToken);
    }
}
