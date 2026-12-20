using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Application.Rubricas.Comandos.BloquearRubrica;
using Ascenso.Postulaciones.Application.Rubricas.Comandos.ClonarRubrica;
using Ascenso.Postulaciones.Application.Rubricas.DTOs;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Rubricas.Agregados;
using Ascenso.Postulaciones.Infrastructure.Persistence;
using Ascenso.Postulaciones.Infrastructure.Persistence.Repositorios;
using Ascenso.Postulaciones.IntegrationTests.Compartido;
using Ascenso.Postulaciones.IntegrationTests.Persistencia;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using NSubstitute;

namespace Ascenso.Postulaciones.IntegrationTests.RF07_Rubricas;

// RF-07 (HU 7.1, HU 7.2 y HU 7.3): Persistencia real en PostgreSQL (Testcontainers), contrato de RubricaRepository, CHECK/UK/FK y concurrencia.
[Collection(ColeccionPostgreSql.Nombre)]
public sealed class RubricaPostgreSqlTests
{
    private static readonly DateTimeOffset _fechaBaseUtc = new(2026, 11, 22, 12, 0, 0, TimeSpan.Zero);

    private readonly PostgreSqlFixture _fixture;

    public RubricaPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    // HU 7.1 (RF-07 / RN-POS-05): Persiste creación, criterios, edición, eliminación física de huérfano y publicación en PostgreSQL real.
    [Fact]
    public async Task CicloVidaPersistencia_CrearEditarEliminarHuerfanoYPublicar_PersisteEstadoFinalEnPostgreSql()
    {
        // Arrange
        var programaBecaId = UuidV7.Nuevo();
        var convocatoriaId = UuidV7.Nuevo();
        var usuarioId = UuidV7.Nuevo();
        var fechaCreacion = _fechaBaseUtc;
        var fechaPublicacion = fechaCreacion.AddMinutes(15);

        Guid rubricaId;
        Guid criterio1Id;
        Guid criterio2Id;
        Guid criterio3Id;

        // Act
        await using (var contextoCreacion = _fixture.CrearContexto())
        {
            var repositorioCreacion = new RubricaRepository(contextoCreacion);
            var rubrica = RubricaEvaluacion.Crear(
                programaBecaId,
                convocatoriaId,
                "Rúbrica Excelencia Académica 2026-II",
                fechaCreacion,
                usuarioId);
            rubricaId = rubrica.Id;

            await repositorioCreacion.AgregarAsync(rubrica);
            await contextoCreacion.GuardarCambiosAsync();
        }

        await using (var contextoAgregar = _fixture.CrearContexto())
        {
            var repositorioAgregar = new RubricaRepository(contextoAgregar);
            var rubrica = (await repositorioAgregar.ObtenerParaActualizarPorIdAsync(rubricaId))!;
            var fechaAgregar = fechaCreacion.AddMinutes(5);

            criterio1Id = rubrica.AgregarCriterio(
                "Promedio académico",
                "Calificación del promedio histórico acumulado",
                40.00m,
                0.00m,
                20.00m,
                fechaAgregar,
                usuarioId).Id;
            criterio2Id = rubrica.AgregarCriterio(
                "Criterio temporal",
                "Criterio que será eliminado",
                20.00m,
                0.00m,
                10.00m,
                fechaAgregar.AddSeconds(1),
                usuarioId).Id;
            criterio3Id = rubrica.AgregarCriterio(
                "Entrevista personal",
                "Evaluación del comité de selección",
                40.00m,
                0.00m,
                100.00m,
                fechaAgregar.AddSeconds(2),
                usuarioId).Id;

            await contextoAgregar.GuardarCambiosAsync();
        }

        await using (var contextoEdicion = _fixture.CrearContexto())
        {
            var repositorioEdicion = new RubricaRepository(contextoEdicion);
            var rubrica = (await repositorioEdicion.ObtenerParaActualizarPorIdAsync(rubricaId))!;
            var fechaEdicion = fechaCreacion.AddMinutes(10);

            rubrica.EditarCriterio(
                criterio1Id,
                "Promedio académico ponderado",
                "Evaluación del promedio ponderado verificado",
                45.50m,
                10.00m,
                20.00m,
                fechaEdicion,
                usuarioId);
            rubrica.EliminarCriterio(criterio2Id, fechaEdicion.AddSeconds(1), usuarioId);
            rubrica.EditarCriterio(
                criterio3Id,
                "Entrevista y ensayo",
                "Evaluación integral de entrevista y ensayo",
                54.50m,
                0.00m,
                1000.00m,
                fechaEdicion.AddSeconds(2),
                usuarioId);

            await contextoEdicion.GuardarCambiosAsync();
        }

        await using (var contextoPublicar = _fixture.CrearContexto())
        {
            var repositorioPublicar = new RubricaRepository(contextoPublicar);
            var rubrica = (await repositorioPublicar.ObtenerParaActualizarPorIdAsync(rubricaId))!;

            rubrica.Publicar(fechaPublicacion, usuarioId);
            await contextoPublicar.GuardarCambiosAsync();
        }

        // Assert
        await using var contextoLectura = _fixture.CrearContexto();
        var repositorioLectura = new RubricaRepository(contextoLectura);
        var rubricaPersistida = await repositorioLectura.ObtenerPorIdAsync(rubricaId);

        (await repositorioLectura.ExistePorProgramaYConvocatoriaAsync(programaBecaId, convocatoriaId))
            .Should().BeTrue();
        rubricaPersistida.Should().NotBeNull();
        rubricaPersistida!.Id.Should().Be(rubricaId);
        rubricaPersistida.Estado.Should().Be(EstadoRubrica.Publicada);
        rubricaPersistida.FechaPublicacion.Should().Be(fechaPublicacion);
        rubricaPersistida.SumaPesos.Should().Be(100.00m);
        rubricaPersistida.DiferenciaPara100.Should().Be(0.00m);
        rubricaPersistida.Criterios.Should().HaveCount(2);

        var criteriosOrdenados = rubricaPersistida.Criterios.OrderBy(criterio => criterio.Orden).ToList();
        criteriosOrdenados[0].Id.Should().Be(criterio1Id);
        criteriosOrdenados[0].Nombre.Should().Be("Promedio académico ponderado");
        criteriosOrdenados[0].PesoPorcentual.Should().Be(45.50m);
        criteriosOrdenados[0].Orden.Should().Be(1);
        criteriosOrdenados[1].Id.Should().Be(criterio3Id);
        criteriosOrdenados[1].Nombre.Should().Be("Entrevista y ensayo");
        criteriosOrdenados[1].PesoPorcentual.Should().Be(54.50m);
        criteriosOrdenados[1].Orden.Should().Be(3);

        var criterioEliminadoEnBd = await contextoLectura.CriteriosEvaluacion
            .AnyAsync(criterio => criterio.Id == criterio2Id);
        criterioEliminadoEnBd.Should().BeFalse();
    }

    // HU 7.1 (RF-07): Consultar una rúbrica o combinación programa/convocatoria inexistente retorna null y false.
    [Fact]
    public async Task ConsultarRubrica_CuandoNoExisteEnBaseDeDatos_RetornaNuloYFalso()
    {
        // Arrange
        await using var contexto = _fixture.CrearContexto();
        var repositorio = new RubricaRepository(contexto);

        // Act
        var rubricaPorId = await repositorio.ObtenerPorIdAsync(UuidV7.Nuevo());
        var rubricaParaActualizar = await repositorio.ObtenerParaActualizarPorIdAsync(UuidV7.Nuevo());
        var existe = await repositorio.ExistePorProgramaYConvocatoriaAsync(UuidV7.Nuevo(), UuidV7.Nuevo());

        // Assert
        rubricaPorId.Should().BeNull();
        rubricaParaActualizar.Should().BeNull();
        existe.Should().BeFalse();
    }

    // HU 7.1 (RF-07): RubricaRepository rechaza Guid.Empty en ObtenerPorIdAsync con ArgumentException.
    [Fact]
    public async Task ObtenerPorId_ConIdentificadorVacio_LanzaArgumentException()
    {
        // Arrange
        await using var contexto = _fixture.CrearContexto();
        var repositorio = new RubricaRepository(contexto);

        // Act
        var accion = () => repositorio.ObtenerPorIdAsync(Guid.Empty);

        // Assert
        await accion.Should().ThrowAsync<ArgumentException>();
    }

    // HU 7.1 (RF-07): RubricaRepository rechaza Guid.Empty en ObtenerParaActualizarPorIdAsync con ArgumentException.
    [Fact]
    public async Task ObtenerParaActualizarPorId_ConIdentificadorVacio_LanzaArgumentException()
    {
        // Arrange
        await using var contexto = _fixture.CrearContexto();
        var repositorio = new RubricaRepository(contexto);

        // Act
        var accion = () => repositorio.ObtenerParaActualizarPorIdAsync(Guid.Empty);

        // Assert
        await accion.Should().ThrowAsync<ArgumentException>();
    }

    // HU 7.1 (RF-07): RubricaRepository rechaza programa o convocatoria vacíos en ExistePorProgramaYConvocatoriaAsync.
    [Theory]
    [MemberData(nameof(ParesConGuidVacio))]
    public async Task ExistePorProgramaYConvocatoria_ConIdentificadorVacio_LanzaArgumentException(
        Guid programaBecaId,
        Guid convocatoriaId)
    {
        // Arrange
        await using var contexto = _fixture.CrearContexto();
        var repositorio = new RubricaRepository(contexto);

        // Act
        var accion = () => repositorio.ExistePorProgramaYConvocatoriaAsync(programaBecaId, convocatoriaId);

        // Assert
        await accion.Should().ThrowAsync<ArgumentException>();
    }

    // HU 7.1 (RF-07 / RN-POS-05): El índice único ux_rubricas_programa_convocatoria impide duplicados y traduce a 409 RUBRICA_DUPLICADA.
    [Fact]
    public async Task CrearRubrica_ConProgramaYConvocatoriaDuplicados_TraduceIndiceUnicoA409RubricaDuplicada()
    {
        // Arrange
        var programaBecaId = UuidV7.Nuevo();
        var convocatoriaId = UuidV7.Nuevo();
        var usuarioId = UuidV7.Nuevo();

        await using (var contexto1 = _fixture.CrearContexto())
        {
            contexto1.Rubricas.Add(RubricaEvaluacion.Crear(
                programaBecaId,
                convocatoriaId,
                "Rúbrica Original",
                _fechaBaseUtc,
                usuarioId));
            await contexto1.GuardarCambiosAsync();
        }

        // Act
        await using var contexto2 = _fixture.CrearContexto();
        contexto2.Rubricas.Add(RubricaEvaluacion.Crear(
            programaBecaId,
            convocatoriaId,
            "Rúbrica Duplicada",
            _fechaBaseUtc.AddMinutes(1),
            usuarioId));

        var accion = () => contexto2.GuardarCambiosAsync();

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<RubricaDuplicadaException>()).Which;
        excepcion.Codigo.Should().Be(RubricaDuplicadaException.CodigoError);
        excepcion.EstadoHttp.Should().Be(409);
    }

    // HU 7.1 (RF-07): El índice único ux_criterios_evaluacion_rubrica_orden impide dos criterios con el mismo orden en una rúbrica.
    [Fact]
    public async Task Criterios_ConOrdenDuplicadoEnMismaRubrica_RechazaPorIndiceUnico()
    {
        // Arrange
        var usuarioId = UuidV7.Nuevo();
        var rubrica = RubricaEvaluacion.Crear(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            "Rúbrica Orden Único",
            _fechaBaseUtc,
            usuarioId);
        var criterio1 = rubrica.AgregarCriterio("Criterio 1", "Descripción 1", 50.00m, 0.00m, 10.00m, _fechaBaseUtc, usuarioId);
        var criterio2 = rubrica.AgregarCriterio("Criterio 2", "Descripción 2", 50.00m, 0.00m, 10.00m, _fechaBaseUtc, usuarioId);

        await using var contexto = _fixture.CrearContexto();
        contexto.Rubricas.Add(rubrica);
        await contexto.GuardarCambiosAsync();

        // Act
        var accionSql = () => contexto.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE postulaciones.criterios_evaluacion
            SET orden = {criterio1.Orden}
            WHERE id = {criterio2.Id}
            """);

        // Assert
        var pgExcepcion = (await accionSql.Should().ThrowAsync<PostgresException>()).Which;
        pgExcepcion.SqlState.Should().Be(PostgresErrorCodes.UniqueViolation);
        pgExcepcion.ConstraintName.Should().Be("ux_criterios_evaluacion_rubrica_orden");
    }

    // HU 7.2 (RF-07): Las restricciones CHECK de bloqueo exigen coherencia entre estado, motivo_bloqueo y fecha_bloqueo.
    [Theory]
    [MemberData(nameof(ViolacionesCheckBloqueo))]
    public async Task BloqueoPersistencia_ConCombinacionIncoherenteEstadoMotivoFecha_RechazaPorCheckConstraint(
        string estadoSql,
        string? motivoSql,
        DateTimeOffset? fechaBloqueoSql,
        string constraintEsperada)
    {
        // Arrange
        var usuarioId = UuidV7.Nuevo();
        var rubrica = RubricaEvaluacion.Crear(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            "Rúbrica Validación CHECKs Bloqueo",
            _fechaBaseUtc,
            usuarioId);
        rubrica.AgregarCriterio("Criterio único", "Descripción", 100.00m, 0.00m, 20.00m, _fechaBaseUtc.AddMinutes(1), usuarioId);

        await using var contexto = _fixture.CrearContexto();
        contexto.Rubricas.Add(rubrica);
        await contexto.GuardarCambiosAsync();

        // Act
        var accionSql = () => contexto.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE postulaciones.rubricas
            SET estado = {estadoSql}, motivo_bloqueo = {motivoSql}, fecha_bloqueo = {fechaBloqueoSql}
            WHERE id = {rubrica.Id}
            """);

        // Assert
        var pgExcepcion = (await accionSql.Should().ThrowAsync<PostgresException>()).Which;
        pgExcepcion.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
        pgExcepcion.ConstraintName.Should().Be(constraintEsperada);
    }

    // HU 7.2 (RF-07 / C1): Dos bloqueos concurrentes producen un único cambio efectivo y dejan el ChangeTracker limpio en el scope perdedor.
    [Fact]
    public async Task BloquearRubrica_ConDosScopesEnParalelo_ResuelveIdempotentementeYDejaChangeTrackerLimpio()
    {
        // Arrange
        var usuarioId = UuidV7.Nuevo();
        var fechaPublicacion = _fechaBaseUtc.AddMinutes(5);
        var fechaHandler1 = _fechaBaseUtc.AddHours(1);
        var fechaHandler2 = _fechaBaseUtc.AddHours(1).AddMinutes(5);
        Guid rubricaId;
        int versionPublicada;

        await using (var contextoSemilla = _fixture.CrearContexto())
        {
            var repoSemilla = new RubricaRepository(contextoSemilla);
            var rubrica = RubricaEvaluacion.Crear(
                UuidV7.Nuevo(),
                UuidV7.Nuevo(),
                "Rúbrica Concurrencia Bloqueo",
                _fechaBaseUtc,
                usuarioId);
            rubrica.AgregarCriterio("Criterio Único", "Descripción", 100.00m, 0.00m, 20.00m, _fechaBaseUtc.AddMinutes(1), usuarioId);
            rubrica.Publicar(fechaPublicacion, usuarioId);
            rubricaId = rubrica.Id;
            versionPublicada = rubrica.Version;

            await repoSemilla.AgregarAsync(rubrica);
            await contextoSemilla.GuardarCambiosAsync();
        }

        var lecturaCompletada1 = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var lecturaCompletada2 = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var barreraLecturas = Task.WhenAll(lecturaCompletada1.Task, lecturaCompletada2.Task);

        await using var contexto1 = _fixture.CrearContexto();
        await using var contexto2 = _fixture.CrearContexto();

        var handler1 = new BloquearRubricaCommandHandler(
            new RubricaRepository(contexto1),
            new UnitOfWorkConBarrera(contexto1, lecturaCompletada1, barreraLecturas),
            new FakeTimeProvider(fechaHandler1));

        var handler2 = new BloquearRubricaCommandHandler(
            new RubricaRepository(contexto2),
            new UnitOfWorkConBarrera(contexto2, lecturaCompletada2, barreraLecturas),
            new FakeTimeProvider(fechaHandler2));

        // Act
        var resultados = await Task.WhenAll(
            Task.Run(() => handler1.HandleAsync(new BloquearRubricaCommand(rubricaId, MotivoBloqueoRubrica.InicioEvaluacion))),
            Task.Run(() => handler2.HandleAsync(new BloquearRubricaCommand(rubricaId, MotivoBloqueoRubrica.PrimeraCalificacion))));

        var cambiosPendientesContexto1 = contexto1.ChangeTracker.HasChanges();
        var cambiosPendientesContexto2 = contexto2.ChangeTracker.HasChanges();

        contexto1.Rubricas.Add(RubricaEvaluacion.Crear(UuidV7.Nuevo(), UuidV7.Nuevo(), "Escritura posterior scope 1", fechaHandler1.AddMinutes(1), usuarioId));
        contexto2.Rubricas.Add(RubricaEvaluacion.Crear(UuidV7.Nuevo(), UuidV7.Nuevo(), "Escritura posterior scope 2", fechaHandler2.AddMinutes(1), usuarioId));
        var filasScope1 = await contexto1.GuardarCambiosAsync();
        var filasScope2 = await contexto2.GuardarCambiosAsync();

        // Assert
        resultados.Should().HaveCount(2);
        resultados[0].Estado.Should().Be("BLOQUEADA");
        resultados[1].Estado.Should().Be("BLOQUEADA");
        resultados[0].SoloLectura.Should().BeTrue();
        resultados[1].SoloLectura.Should().BeTrue();
        resultados[0].MotivoBloqueo.Should().Be(resultados[1].MotivoBloqueo);
        resultados[0].FechaBloqueo.Should().Be(resultados[1].FechaBloqueo);

        cambiosPendientesContexto1.Should().BeFalse();
        cambiosPendientesContexto2.Should().BeFalse();
        filasScope1.Should().Be(1);
        filasScope2.Should().Be(1);

        await using var contextoVerificacion = _fixture.CrearContexto();
        var rubricaFinal = await new RubricaRepository(contextoVerificacion).ObtenerPorIdAsync(rubricaId);

        rubricaFinal.Should().NotBeNull();
        rubricaFinal!.Estado.Should().Be(EstadoRubrica.Bloqueada);
        rubricaFinal.Version.Should().Be(versionPublicada + 1);
        rubricaFinal.UsuarioModificacionId.Should().Be(UsuarioSistema.Id);
        (rubricaFinal.MotivoBloqueo, rubricaFinal.FechaBloqueo).Should().BeOneOf(
            (MotivoBloqueoRubrica.InicioEvaluacion, fechaHandler1),
            (MotivoBloqueoRubrica.PrimeraCalificacion, fechaHandler2));
    }

    // HU 7.3 (RF-07): La clonación persiste rubrica_origen_clonada_id y criterios nuevos independientes sin alterar el origen.
    [Fact]
    public async Task ClonarRubrica_EnPostgreSqlReal_PersisteOrigenClonadaIdYCriteriosIndependientes()
    {
        // Arrange
        var usuarioId = UuidV7.Nuevo();
        var programaOrigenId = UuidV7.Nuevo();
        var convocatoriaOrigenId = UuidV7.Nuevo();
        var convocatoriaDestinoId = UuidV7.Nuevo();
        var fechaClonacion = _fechaBaseUtc.AddDays(1);
        Guid rubricaOrigenId;
        Guid[] criteriosOrigenIds;

        await using (var contextoOrigen = _fixture.CrearContexto())
        {
            var repoOrigen = new RubricaRepository(contextoOrigen);
            var origen = RubricaEvaluacion.Crear(
                programaOrigenId,
                convocatoriaOrigenId,
                "Rúbrica Excelencia 2026-II",
                _fechaBaseUtc,
                usuarioId);
            var criterio1 = origen.AgregarCriterio("Mérito académico", "Promedio ponderado", 60.00m, 0.00m, 20.00m, _fechaBaseUtc, usuarioId);
            var criterio2 = origen.AgregarCriterio("Entrevista", "Evaluación cualitativa", 40.00m, 0.00m, 100.00m, _fechaBaseUtc, usuarioId);
            origen.Publicar(_fechaBaseUtc.AddMinutes(5), usuarioId);

            rubricaOrigenId = origen.Id;
            criteriosOrigenIds = [criterio1.Id, criterio2.Id];

            await repoOrigen.AgregarAsync(origen);
            await contextoOrigen.GuardarCambiosAsync();
        }

        // Act
        Guid rubricaClonadaId;
        await using (var contextoClonar = _fixture.CrearContexto())
        {
            var repoClonar = new RubricaRepository(contextoClonar);
            var origenCargada = (await repoClonar.ObtenerPorIdAsync(rubricaOrigenId))!;

            var clon = origenCargada.Clonar(
                convocatoriaDestinoId,
                programaBecaDestinoId: null,
                nombrePersonalizado: null,
                fechaClonacion,
                usuarioId);
            rubricaClonadaId = clon.Id;

            await repoClonar.AgregarAsync(clon);
            await contextoClonar.GuardarCambiosAsync();
        }

        // Assert
        await using var contextoLectura = _fixture.CrearContexto();
        var repoLectura = new RubricaRepository(contextoLectura);
        var clonCargado = await repoLectura.ObtenerPorIdAsync(rubricaClonadaId);
        var origenCargado = await repoLectura.ObtenerPorIdAsync(rubricaOrigenId);

        clonCargado.Should().NotBeNull();
        clonCargado!.RubricaOrigenClonadaId.Should().Be(rubricaOrigenId);
        clonCargado.ProgramaBecaId.Should().Be(programaOrigenId);
        clonCargado.ConvocatoriaId.Should().Be(convocatoriaDestinoId);
        clonCargado.Nombre.Should().Be("Rúbrica Excelencia 2026-II");
        clonCargado.Estado.Should().Be(EstadoRubrica.Borrador);
        clonCargado.FechaPublicacion.Should().BeNull();
        clonCargado.MotivoBloqueo.Should().BeNull();
        clonCargado.FechaBloqueo.Should().BeNull();
        clonCargado.Criterios.Should().HaveCount(2);
        clonCargado.Criterios.Select(c => c.Id).Should().NotIntersectWith(criteriosOrigenIds);
        clonCargado.Criterios.OrderBy(c => c.Orden).Select(c => (c.Nombre, c.PesoPorcentual, c.Orden))
            .Should().Equal(("Mérito académico", 60.00m, 1), ("Entrevista", 40.00m, 2));

        origenCargado.Should().NotBeNull();
        origenCargado!.RubricaOrigenClonadaId.Should().BeNull();
        origenCargado.Estado.Should().Be(EstadoRubrica.Publicada);
        origenCargado.Criterios.Select(c => c.Id).Should().BeEquivalentTo(criteriosOrigenIds);
    }

    // HU 7.3 (RF-07): PostgreSQL impide auto-referencia de clonación (CHECK) y borrado físico de rúbrica origen con clones (FK Restrict).
    [Fact]
    public async Task ClonarRubrica_ConAutoReferenciaYBorradoDeOrigenConClones_RechazaPorCheckYForeignKey()
    {
        // Arrange
        var usuarioId = UuidV7.Nuevo();
        var origen = RubricaEvaluacion.Crear(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            "Rúbrica Origen Protegida",
            _fechaBaseUtc,
            usuarioId);
        origen.AgregarCriterio("Criterio único", "Descripción", 100.00m, 0.00m, 20.00m, _fechaBaseUtc, usuarioId);
        origen.Publicar(_fechaBaseUtc.AddMinutes(1), usuarioId);

        await using (var contextoSemilla = _fixture.CrearContexto())
        {
            contextoSemilla.Rubricas.Add(origen);
            await contextoSemilla.GuardarCambiosAsync();
        }

        Guid clonId;
        await using (var contextoClon = _fixture.CrearContexto())
        {
            var clon = origen.Clonar(
                UuidV7.Nuevo(),
                programaBecaDestinoId: null,
                nombrePersonalizado: "Rúbrica Clon Dependiente",
                _fechaBaseUtc.AddMinutes(2),
                usuarioId);
            clonId = clon.Id;
            contextoClon.Rubricas.Add(clon);
            await contextoClon.GuardarCambiosAsync();
        }

        // Act
        await using var contextoRestricciones = _fixture.CrearContexto();
        var accionAutoReferencia = () => contextoRestricciones.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE postulaciones.rubricas
            SET rubrica_origen_clonada_id = id
            WHERE id = {origen.Id}
            """);

        var accionBorradoOrigen = () => contextoRestricciones.Database.ExecuteSqlInterpolatedAsync($"""
            DELETE FROM postulaciones.rubricas
            WHERE id = {origen.Id}
            """);

        // Assert
        var exCheck = (await accionAutoReferencia.Should().ThrowAsync<PostgresException>()).Which;
        exCheck.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
        exCheck.ConstraintName.Should().Be("ck_rubricas_origen_clonada_distinta");

        var exFk = (await accionBorradoOrigen.Should().ThrowAsync<PostgresException>()).Which;
        exFk.SqlState.Should().Be(PostgresErrorCodes.ForeignKeyViolation);
        exFk.ConstraintName.Should().Be("fk_rubricas_rubrica_origen_clonada");

        var clonSigueEnBd = await contextoRestricciones.Rubricas.AnyAsync(rubrica => rubrica.Id == clonId);
        clonSigueEnBd.Should().BeTrue();
    }

    // HU 7.3 (RF-07 / RN-POS-05): Dos clonaciones concurrentes al mismo destino persisten una sola y rechazan la otra con 409.
    [Fact]
    public async Task ClonarRubrica_ConDosScopesConcurrentesAlMismoDestino_PersisteUnaYRechazaOtraCon409Duplicada()
    {
        // Arrange
        var usuarioId = UuidV7.Nuevo();
        var programaDestinoId = UuidV7.Nuevo();
        var convocatoriaDestinoId = UuidV7.Nuevo();
        Guid rubricaOrigenId;

        await using (var contextoSemilla = _fixture.CrearContexto())
        {
            var origen = RubricaEvaluacion.Crear(
                UuidV7.Nuevo(),
                UuidV7.Nuevo(),
                "Rúbrica Origen Concurrencia",
                _fechaBaseUtc,
                usuarioId);
            origen.AgregarCriterio("Criterio único", "Descripción", 100.00m, 0.00m, 20.00m, _fechaBaseUtc, usuarioId);
            origen.Publicar(_fechaBaseUtc.AddMinutes(1), usuarioId);
            rubricaOrigenId = origen.Id;

            contextoSemilla.Rubricas.Add(origen);
            await contextoSemilla.GuardarCambiosAsync();
        }

        var servicios = new ServiceCollection();
        servicios.AddDbContext<PostulacionesDbContext>(opciones =>
            opciones.UseNpgsql(
                _fixture.CadenaConexion,
                npgsql => npgsql.MigrationsHistoryTable(
                    "__ef_migrations_history",
                    PostulacionesDbContext.Esquema)));
        servicios.AddScoped<IRubricaRepository, RubricaRepository>();
        await using var proveedor = servicios.BuildServiceProvider();

        var lecturaCompletada1 = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var lecturaCompletada2 = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var barreraLecturas = Task.WhenAll(lecturaCompletada1.Task, lecturaCompletada2.Task);

        var usuarioActual = Substitute.For<IUsuarioActual>();
        usuarioActual.EstaAutenticado.Returns(true);
        usuarioActual.UsuarioId.Returns(usuarioId);

        var comando = new ClonarRubricaCommand(
            rubricaOrigenId,
            convocatoriaDestinoId,
            programaDestinoId,
            "Rúbrica Clon Concurrente");

        // Act
        var resultados = await Task.WhenAll(
            EjecutarClonacionEnScopeAsync(proveedor, usuarioActual, lecturaCompletada1, barreraLecturas, _fechaBaseUtc.AddMinutes(5), comando),
            EjecutarClonacionEnScopeAsync(proveedor, usuarioActual, lecturaCompletada2, barreraLecturas, _fechaBaseUtc.AddMinutes(6), comando));

        // Assert
        resultados.Count(resultado => resultado.Resultado is not null).Should().Be(1);
        resultados.Count(resultado => resultado.Excepcion is not null).Should().Be(1);

        var exitoso = resultados.Single(resultado => resultado.Resultado is not null).Resultado!;
        exitoso.RubricaOrigenClonadaId.Should().Be(rubricaOrigenId);
        exitoso.ProgramaBecaId.Should().Be(programaDestinoId);
        exitoso.ConvocatoriaId.Should().Be(convocatoriaDestinoId);

        var excepcion = resultados.Single(resultado => resultado.Excepcion is not null).Excepcion
            .Should().BeOfType<RubricaDuplicadaException>().Subject;
        excepcion.EstadoHttp.Should().Be(409);
        excepcion.Codigo.Should().Be(RubricaDuplicadaException.CodigoError);

        await using var contextoVerificacion = _fixture.CrearContexto();
        var cantidadPersistida = await contextoVerificacion.Rubricas
            .CountAsync(rubrica => rubrica.ProgramaBecaId == programaDestinoId && rubrica.ConvocatoriaId == convocatoriaDestinoId);
        cantidadPersistida.Should().Be(1);
    }

    public static TheoryData<Guid, Guid> ParesConGuidVacio()
        => new()
        {
            { Guid.Empty, UuidV7.Nuevo() },
            { UuidV7.Nuevo(), Guid.Empty }
        };

    public static TheoryData<string, string?, DateTimeOffset?, string> ViolacionesCheckBloqueo()
        => new()
        {
            { "BLOQUEADA", null, null, "ck_rubricas_bloqueo_coherente" },
            { "BLOQUEADA", "INICIO_EVALUACION", null, "ck_rubricas_bloqueo_coherente" },
            { "BLOQUEADA", null, _fechaBaseUtc, "ck_rubricas_bloqueo_coherente" },
            { "BORRADOR", "INICIO_EVALUACION", _fechaBaseUtc, "ck_rubricas_bloqueo_coherente" },
            { "PUBLICADA", "PRIMERA_CALIFICACION", _fechaBaseUtc, "ck_rubricas_bloqueo_coherente" },
            { "BLOQUEADA", "MOTIVO_INVALIDO", _fechaBaseUtc, "ck_rubricas_motivo_bloqueo_valido" }
        };

    private static async Task<(RubricaDto? Resultado, Exception? Excepcion)> EjecutarClonacionEnScopeAsync(
        IServiceProvider proveedor,
        IUsuarioActual usuarioActual,
        TaskCompletionSource lecturaPropiaLista,
        Task barreraAmbosLeidos,
        DateTimeOffset instanteUtc,
        ClonarRubricaCommand comando)
    {
        await using var scope = proveedor.CreateAsyncScope();
        var contexto = scope.ServiceProvider.GetRequiredService<PostulacionesDbContext>();
        var repositorio = scope.ServiceProvider.GetRequiredService<IRubricaRepository>();
        var handler = new ClonarRubricaCommandHandler(
            usuarioActual,
            repositorio,
            new UnitOfWorkConBarrera(contexto, lecturaPropiaLista, barreraAmbosLeidos),
            new ClonarRubricaCommandValidator(),
            new FakeTimeProvider(instanteUtc));

        try
        {
            var resultado = await handler.HandleAsync(comando);
            return (resultado, null);
        }
        catch (Exception ex)
        {
            return (null, ex);
        }
    }

    private sealed class UnitOfWorkConBarrera : IUnitOfWork
    {
        private readonly IUnitOfWork _interno;
        private readonly TaskCompletionSource _lecturaPropiaLista;
        private readonly Task _barreraAmbosLeidos;

        public UnitOfWorkConBarrera(
            IUnitOfWork interno,
            TaskCompletionSource lecturaPropiaLista,
            Task barreraAmbosLeidos)
        {
            _interno = interno;
            _lecturaPropiaLista = lecturaPropiaLista;
            _barreraAmbosLeidos = barreraAmbosLeidos;
        }

        public async Task<int> GuardarCambiosAsync(CancellationToken cancellationToken = default)
        {
            _lecturaPropiaLista.TrySetResult();
            await _barreraAmbosLeidos.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken);
            return await _interno.GuardarCambiosAsync(cancellationToken);
        }
    }
}
