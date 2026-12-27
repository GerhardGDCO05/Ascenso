using Ascenso.Postulaciones.Application.Consolidacion.Comandos.ConfirmarRankingConvocatoria;
using Ascenso.Postulaciones.Application.Consolidacion.Comandos.RevisarDiscrepanciaConsolidacion;
using Ascenso.Postulaciones.Application.Consolidacion.Consultas.ConsultarAdjudicabilidadPostulacion;
using Ascenso.Postulaciones.Application.Consolidacion.Consultas.ObtenerRankingConvocatoria;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Application.ListaEspera.Servicios;
using Ascenso.Postulaciones.Domain.Asignaciones.Agregados;
using Ascenso.Postulaciones.Domain.Comites.Agregados;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Consolidacion.Agregados;
using Ascenso.Postulaciones.Domain.Consolidacion.ObjetosValor;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Evaluaciones.ObjetosValor;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Infrastructure.Persistence;
using Ascenso.Postulaciones.Infrastructure.Persistence.Repositorios;
using Ascenso.Postulaciones.IntegrationTests.Compartido;
using Ascenso.Postulaciones.IntegrationTests.Persistencia;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NSubstitute;

namespace Ascenso.Postulaciones.IntegrationTests.RF09_Consolidacion;

// RF-09 (HU 9.2): Persistencia real en PostgreSQL (Testcontainers) de ranking — repositorios, corte provisional, confirmación atómica con EntradaListaEspera, CHECK/UK y concurrencia.
[Collection(ColeccionPostgreSql.Nombre)]
public sealed class RankingPostgreSqlTests
{
    private static readonly DateTimeOffset _fechaBaseUtc = new(2026, 11, 26, 10, 0, 0, TimeSpan.Zero);

    private readonly PostgreSqlFixture _fixture;

    public RankingPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    // HU 9.2 (RF-09 / RN-POS-08): Consultar ranking provisional aplica el corte efectivo por cupo y presupuesto descontando renovaciones.
    [Fact]
    public async Task ObtenerRankingProvisional_ConCupoYPresupuestoDescontandoRenovaciones_CalculaCorteEnPostgreSql()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var programaId = UuidV7.Nuevo();
        var actorId = UuidV7.Nuevo();
        var p1 = UuidV7.Nuevo();
        var p2 = UuidV7.Nuevo();
        var p3 = UuidV7.Nuevo();
        var p4 = UuidV7.Nuevo();

        await using (var contextoSemilla = _fixture.CrearContexto())
        {
            contextoSemilla.ResultadosConsolidadosRanking.AddRange(
                CrearResultadoProvisional(convocatoriaId, p1, 95.00m, _fechaBaseUtc.AddMinutes(1), actorId),
                CrearResultadoProvisional(convocatoriaId, p2, 89.00m, _fechaBaseUtc.AddMinutes(2), actorId),
                CrearResultadoProvisional(convocatoriaId, p3, 82.00m, _fechaBaseUtc.AddMinutes(3), actorId),
                CrearResultadoProvisional(convocatoriaId, p4, 75.00m, _fechaBaseUtc.AddMinutes(4), actorId));
            await contextoSemilla.GuardarCambiosAsync();
        }

        var disponibilidadClient = CrearStubDisponibilidad(convocatoriaId, programaId, 4, 3, 6000.00m, 2500.00m);
        var proveedorMonto = CrearStubMontos(convocatoriaId, programaId, new Dictionary<Guid, decimal>
        {
            [p1] = 1500.00m,
            [p2] = 1500.00m,
            [p3] = 1500.00m,
            [p4] = 1500.00m
        });

        // Act
        await using var contextoConsulta = _fixture.CrearContexto();
        var handler = new ObtenerRankingConvocatoriaQueryHandler(
            new RankingConvocatoriaRepository(contextoConsulta),
            disponibilidadClient,
            proveedorMonto,
            new ObtenerRankingConvocatoriaQueryValidator());
        var ranking = await handler.HandleAsync(new ObtenerRankingConvocatoriaQuery(convocatoriaId, Pagina: 1, Tamano: 20));

        // Assert
        ranking.EstadoRanking.Should().Be("PROVISIONAL");
        ranking.TotalPostulantes.Should().Be(4);
        ranking.TotalDentroDeCupo.Should().Be(2);
        ranking.TotalListaDeEspera.Should().Be(2);
        ranking.MontoTotalDentroDeCupo.Should().Be(3000.00m);
        ranking.Disponibilidad.Should().NotBeNull();
        ranking.Disponibilidad!.CuposDisponiblesEfectivos.Should().Be(3);
        ranking.Disponibilidad.PresupuestoDisponibleEfectivo.Should().Be(3500.00m);
        ranking.Elementos.Items.Select(e => (e.PostulacionId, e.PosicionRanking, e.Clasificacion))
            .Should().Equal(
                (p1, 1, "DENTRO_DE_CUPO"),
                (p2, 2, "DENTRO_DE_CUPO"),
                (p3, 3, "LISTA_DE_ESPERA"),
                (p4, 4, "LISTA_DE_ESPERA"));
        contextoConsulta.ChangeTracker.Entries().Should().BeEmpty();
    }

    // HU 9.2 (RF-09 / RN-POS-08): Empate en línea de corte bloquea confirmación con 422 sin alterar filas en PostgreSQL.
    [Fact]
    public async Task ConfirmarRanking_ConEmpateEnLineaDeCorte_Lanza422SinModificarBaseDeDatos()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var programaId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var p1 = UuidV7.Nuevo();
        var p2 = UuidV7.Nuevo();
        var p3 = UuidV7.Nuevo();

        await using (var contextoSemilla = _fixture.CrearContexto())
        {
            contextoSemilla.ResultadosConsolidadosRanking.AddRange(
                CrearResultadoProvisional(convocatoriaId, p1, 95.00m, _fechaBaseUtc.AddMinutes(1), coordinadorId),
                CrearResultadoProvisional(convocatoriaId, p2, 88.00m, _fechaBaseUtc.AddMinutes(2), coordinadorId),
                CrearResultadoProvisional(convocatoriaId, p3, 88.00m, _fechaBaseUtc.AddMinutes(3), coordinadorId));
            await contextoSemilla.GuardarCambiosAsync();
        }

        var disponibilidadClient = CrearStubDisponibilidad(convocatoriaId, programaId, 2, 2, 10000.00m, 0.00m);
        var proveedorMonto = CrearStubMontos(convocatoriaId, programaId, new Dictionary<Guid, decimal>
        {
            [p1] = 1000.00m,
            [p2] = 1000.00m,
            [p3] = 1000.00m
        });

        // Act
        await using (var contextoConfirmar = _fixture.CrearContexto())
        {
            var handler = CrearConfirmarHandler(contextoConfirmar, coordinadorId, _fechaBaseUtc.AddHours(1), disponibilidadClient, proveedorMonto);
            var accion = () => handler.HandleAsync(new ConfirmarRankingConvocatoriaCommand(convocatoriaId));
            var ex = (await accion.Should().ThrowAsync<EmpatesSinResolverEnCorteException>()).Which;
            ex.Codigo.Should().Be(EmpatesSinResolverEnCorteException.CodigoError);
            ex.EstadoHttp.Should().Be(422);
        }

        // Assert
        await using var contextoVerificar = _fixture.CrearContexto();
        var filas = await contextoVerificar.ResultadosConsolidadosRanking
            .AsNoTracking()
            .Where(r => r.ConvocatoriaId == convocatoriaId)
            .ToListAsync();

        filas.Should().HaveCount(3);
        filas.Should().OnlyContain(r =>
            r.EstadoConfirmacionRanking == EstadoRanking.Provisional
            && r.PosicionRanking == null
            && r.MontoEstimadoBeca == null
            && r.Clasificacion == null
            && r.FechaConfirmacionRanking == null
            && r.ConfirmadoPorUsuarioId == null
            && r.Version == 1);
    }

    // HU 9.2 (RF-09): ConsultaEstadoEvaluacionesConvocatoriaRepository bloquea confirmación por asignaciones pendientes o sin consolidar e ignora REASIGNADA_POR_CONFLICTO.
    [Fact]
    public async Task ConfirmarRanking_ConEvaluacionesPendientesOSinConsolidar_BloqueaEIgnoraReasignadasPorConflicto()
    {
        // Arrange
        var programaId = UuidV7.Nuevo();
        var convocatoriaId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var evaluador1Id = UuidV7.Nuevo();
        var evaluador2Id = UuidV7.Nuevo();
        var evaluadorConflictoId = UuidV7.Nuevo();
        var postulacionConsolidadaId = UuidV7.Nuevo();
        var postulacionSinConsolidarId = UuidV7.Nuevo();

        var comite = ComiteEvaluador.Crear(programaId, convocatoriaId, "Comité Ranking PG", evaluador1Id, _fechaBaseUtc, coordinadorId);
        var miembro1 = comite.Miembros.Single();
        var miembro2 = comite.AgregarMiembro(evaluador2Id, TipoEvaluador.Externo, _fechaBaseUtc.AddMinutes(1), coordinadorId);
        var miembroConflicto = comite.AgregarMiembro(evaluadorConflictoId, TipoEvaluador.Interno, _fechaBaseUtc.AddMinutes(2), coordinadorId);

        var asig1 = AsignacionEvaluacion.Crear(comite, miembro1.Id, postulacionConsolidadaId, _fechaBaseUtc.AddMinutes(3), _fechaBaseUtc.AddDays(5), coordinadorId);
        asig1.IniciarEvaluacion(_fechaBaseUtc.AddMinutes(4), evaluador1Id);
        asig1.CompletarEvaluacion(_fechaBaseUtc.AddMinutes(5), evaluador1Id);

        var asig2 = AsignacionEvaluacion.Crear(comite, miembro2.Id, postulacionConsolidadaId, _fechaBaseUtc.AddMinutes(3), _fechaBaseUtc.AddDays(5), coordinadorId);
        asig2.IniciarEvaluacion(_fechaBaseUtc.AddMinutes(4), evaluador2Id);
        asig2.CompletarEvaluacion(_fechaBaseUtc.AddMinutes(5), evaluador2Id);

        var asigConflicto = AsignacionEvaluacion.Crear(comite, miembroConflicto.Id, postulacionConsolidadaId, _fechaBaseUtc.AddMinutes(3), _fechaBaseUtc.AddDays(5), coordinadorId);
        var asigSinConsolidar = AsignacionEvaluacion.Crear(comite, miembro1.Id, postulacionSinConsolidarId, _fechaBaseUtc.AddMinutes(6), _fechaBaseUtc.AddDays(5), coordinadorId);

        await using (var contextoSemilla = _fixture.CrearContexto())
        {
            contextoSemilla.ComitesEvaluadores.Add(comite);
            contextoSemilla.AsignacionesEvaluacion.AddRange(asig1, asig2, asigConflicto, asigSinConsolidar);
            contextoSemilla.ResultadosConsolidadosRanking.Add(
                CrearResultadoProvisional(convocatoriaId, postulacionConsolidadaId, 90.00m, _fechaBaseUtc.AddMinutes(10), coordinadorId));
            await contextoSemilla.GuardarCambiosAsync();

            await contextoSemilla.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE postulaciones.asignaciones_evaluacion
                SET estado = 'REASIGNADA_POR_CONFLICTO'
                WHERE id = {asigConflicto.Id}
                """);
        }

        var disponibilidadDummy = Substitute.For<IDisponibilidadRankingClient>();
        var montoDummy = Substitute.For<IProveedorMontoEstimadoBeca>();

        // Act & Assert — 1. Asignación en estado PENDIENTE bloquea con 409
        await using (var contextoPendiente = _fixture.CrearContexto())
        {
            var handler = CrearConfirmarHandler(contextoPendiente, coordinadorId, _fechaBaseUtc.AddHours(1), disponibilidadDummy, montoDummy);
            var accion = () => handler.HandleAsync(new ConfirmarRankingConvocatoriaCommand(convocatoriaId));
            var ex = (await accion.Should().ThrowAsync<EvaluacionesPendientesParaConsolidarException>()).Which;
            ex.Codigo.Should().Be(EvaluacionesPendientesParaConsolidarException.CodigoError);
            ex.EstadoHttp.Should().Be(409);
        }

        // Act & Assert — 2. Asignación COMPLETADA sin resultado consolidado también bloquea con 409
        await using (var contextoCompletar = _fixture.CrearContexto())
        {
            await contextoCompletar.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE postulaciones.asignaciones_evaluacion
                SET estado = 'COMPLETADA'
                WHERE id = {asigSinConsolidar.Id}
                """);
            var handler = CrearConfirmarHandler(contextoCompletar, coordinadorId, _fechaBaseUtc.AddHours(1), disponibilidadDummy, montoDummy);
            var accion = () => handler.HandleAsync(new ConfirmarRankingConvocatoriaCommand(convocatoriaId));
            (await accion.Should().ThrowAsync<EvaluacionesPendientesParaConsolidarException>())
                .Which.Codigo.Should().Be(EvaluacionesPendientesParaConsolidarException.CodigoError);
        }

        // Act & Assert — 3. Al pasar la asignación sin consolidar a REASIGNADA_POR_CONFLICTO, deja de bloquear
        await using (var contextoReasignar = _fixture.CrearContexto())
        {
            await contextoReasignar.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE postulaciones.asignaciones_evaluacion
                SET estado = 'REASIGNADA_POR_CONFLICTO'
                WHERE id = {asigSinConsolidar.Id}
                """);
            var existenPendientes = await new ConsultaEstadoEvaluacionesConvocatoriaRepository(contextoReasignar)
                .ExistenEvaluacionesPendientesOSinConsolidarAsync(convocatoriaId);
            existenPendientes.Should().BeFalse();
        }
    }

    // HU 9.2 (RF-09 / RN-POS-08): Confirmar ranking exige acuse ante discrepancia, persiste PROVISIONAL→CONFIRMADO + EntradaListaEspera atómicamente y bloquea mutaciones posteriores.
    [Fact]
    public async Task ConfirmarRanking_ConDiscrepanciaYAcuse_ConfirmaAtomicamenteGeneraListaEsperaYBloqueaMutaciones()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var programaId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var fechaConfirmacionLocal = new DateTimeOffset(2026, 11, 26, 10, 30, 0, TimeSpan.FromHours(-4));
        var fechaConfirmacionUtc = fechaConfirmacionLocal.ToUniversalTime();

        var postulacionDentro1 = UuidV7.Nuevo();
        var postulacionDentro2ConAlerta = UuidV7.Nuevo();
        var postulacionEspera1 = UuidV7.Nuevo();

        await using (var contextoSemilla = _fixture.CrearContexto())
        {
            contextoSemilla.ResultadosConsolidadosRanking.AddRange(
                CrearResultadoProvisional(convocatoriaId, postulacionDentro1, 96.00m, _fechaBaseUtc.AddMinutes(1), coordinadorId),
                CrearResultadoProvisional(convocatoriaId, postulacionDentro2ConAlerta, 90.00m, _fechaBaseUtc.AddMinutes(2), coordinadorId, alertaDiscrepancia: true),
                CrearResultadoProvisional(convocatoriaId, postulacionEspera1, 81.50m, _fechaBaseUtc.AddMinutes(3), coordinadorId));
            await contextoSemilla.GuardarCambiosAsync();
        }

        var disponibilidadClient = CrearStubDisponibilidad(convocatoriaId, programaId, 2, 2, 5000.00m, 1000.00m);
        var proveedorMonto = CrearStubMontos(convocatoriaId, programaId, new Dictionary<Guid, decimal>
        {
            [postulacionDentro1] = 1500.00m,
            [postulacionDentro2ConAlerta] = 1500.00m,
            [postulacionEspera1] = 1500.00m
        });

        // Act — 1. Adjudicabilidad previa: false con RANKING_NO_CONFIRMADO
        await using (var contextoAdjPrevio = _fixture.CrearContexto())
        {
            var adjHandler = new ConsultarAdjudicabilidadPostulacionQueryHandler(
                new ResultadoConsolidadoRepository(contextoAdjPrevio),
                new EntradaListaEsperaRepository(contextoAdjPrevio),
                new PostulacionRepository(contextoAdjPrevio),
                new PostulanteRepository(contextoAdjPrevio),
                new ConsultarAdjudicabilidadPostulacionQueryValidator());
            var adjPrevia = await adjHandler.HandleAsync(new ConsultarAdjudicabilidadPostulacionQuery(postulacionDentro1));
            adjPrevia.Adjudicable.Should().BeFalse();
            adjPrevia.MotivoNoAdjudicable.Should().Be("RANKING_NO_CONFIRMADO");
        }

        // Act — 2. Sin acuse de advertencia -> 422 DISCREPANCIAS_SIN_REVISAR_EN_CORTE
        await using (var contextoSinAcuse = _fixture.CrearContexto())
        {
            var handler = CrearConfirmarHandler(contextoSinAcuse, coordinadorId, fechaConfirmacionLocal, disponibilidadClient, proveedorMonto);
            var accion = () => handler.HandleAsync(new ConfirmarRankingConvocatoriaCommand(convocatoriaId, ConfirmarConAdvertenciaDiscrepancias: false));
            var ex = (await accion.Should().ThrowAsync<DiscrepanciasSinRevisarEnCorteException>()).Which;
            ex.Codigo.Should().Be(DiscrepanciasSinRevisarEnCorteException.CodigoError);
            ex.EstadoHttp.Should().Be(422);
        }

        // Act — 3. Con acuse -> confirma atómicamente ranking + EntradaListaEspera en PostgreSQL
        await using (var contextoConfirmar = _fixture.CrearContexto())
        {
            var handler = CrearConfirmarHandler(contextoConfirmar, coordinadorId, fechaConfirmacionLocal, disponibilidadClient, proveedorMonto);
            var confirmadoDto = await handler.HandleAsync(
                new ConfirmarRankingConvocatoriaCommand(convocatoriaId, ConfirmarConAdvertenciaDiscrepancias: true));

            confirmadoDto.EstadoRanking.Should().Be("CONFIRMADO");
            confirmadoDto.FechaConfirmacionRanking.Should().Be(fechaConfirmacionUtc);
            confirmadoDto.ConfirmadoPorUsuarioId.Should().Be(coordinadorId);
            confirmadoDto.TotalPostulantes.Should().Be(3);
            confirmadoDto.TotalDentroDeCupo.Should().Be(2);
            confirmadoDto.TotalListaDeEspera.Should().Be(1);
            confirmadoDto.MontoTotalDentroDeCupo.Should().Be(3000.00m);
        }

        // Assert — 4. Verificar filas confirmadas y EntradaListaEspera generada en la misma transacción
        await using (var contextoVerificarBd = _fixture.CrearContexto())
        {
            var filas = await new RankingConvocatoriaRepository(contextoVerificarBd)
                .ListarPorConvocatoriaAsync(convocatoriaId);
            var entradasEspera = await new EntradaListaEsperaRepository(contextoVerificarBd)
                .ListarPorConvocatoriaAsync(convocatoriaId);

            filas.Should().HaveCount(3);
            filas.Select(f => (
                    f.PostulacionId,
                    f.EstadoConfirmacionRanking,
                    f.PosicionRanking,
                    f.MontoEstimadoBeca,
                    f.Clasificacion,
                    f.FechaConfirmacionRanking,
                    f.ConfirmadoPorUsuarioId,
                    f.Version))
                .Should().Equal(
                    (postulacionDentro1, EstadoRanking.Confirmado, 1, 1500.00m, ClasificacionRanking.DentroDeCupo, fechaConfirmacionUtc, coordinadorId, 2),
                    (postulacionDentro2ConAlerta, EstadoRanking.Confirmado, 2, 1500.00m, ClasificacionRanking.DentroDeCupo, fechaConfirmacionUtc, coordinadorId, 2),
                    (postulacionEspera1, EstadoRanking.Confirmado, 3, 1500.00m, ClasificacionRanking.ListaDeEspera, fechaConfirmacionUtc, coordinadorId, 2));

            entradasEspera.Should().ContainSingle();
            entradasEspera[0].PostulacionId.Should().Be(postulacionEspera1);
            entradasEspera[0].ConvocatoriaId.Should().Be(convocatoriaId);
            entradasEspera[0].ProgramaBecaId.Should().Be(programaId);
            entradasEspera[0].PosicionOrden.Should().Be(1);
            entradasEspera[0].MontoEstimadoBecaSnapshot.Should().Be(1500.00m);
            entradasEspera[0].Estado.Should().Be(EstadoListaEspera.EnEspera);
        }

        // Assert — 5. Fotografía inmutable sin consultar MS-PRG + adjudicabilidad final + bloqueo de mutaciones
        var disponibilidadDummy = Substitute.For<IDisponibilidadRankingClient>();
        var proveedorMontoDummy = Substitute.For<IProveedorMontoEstimadoBeca>();

        await using (var contextoConsulta = _fixture.CrearContexto())
        {
            var obtenerHandler = new ObtenerRankingConvocatoriaQueryHandler(
                new RankingConvocatoriaRepository(contextoConsulta),
                disponibilidadDummy,
                proveedorMontoDummy,
                new ObtenerRankingConvocatoriaQueryValidator());
            var fotografia = await obtenerHandler.HandleAsync(
                new ObtenerRankingConvocatoriaQuery(convocatoriaId, Clasificacion: "DENTRO_DE_CUPO", Pagina: 1, Tamano: 10));

            fotografia.EstadoRanking.Should().Be("CONFIRMADO");
            fotografia.Disponibilidad.Should().BeNull();
            fotografia.Elementos.Items.Select(e => e.PostulacionId).Should().Equal(postulacionDentro1, postulacionDentro2ConAlerta);
            disponibilidadDummy.ReceivedCalls().Should().BeEmpty();
            proveedorMontoDummy.ReceivedCalls().Should().BeEmpty();
        }

        await using (var contextoAdjudicabilidad = _fixture.CrearContexto())
        {
            var adjHandler = new ConsultarAdjudicabilidadPostulacionQueryHandler(
                new ResultadoConsolidadoRepository(contextoAdjudicabilidad),
                new EntradaListaEsperaRepository(contextoAdjudicabilidad),
                new PostulacionRepository(contextoAdjudicabilidad),
                new PostulanteRepository(contextoAdjudicabilidad),
                new ConsultarAdjudicabilidadPostulacionQueryValidator());

            var adjDentro = await adjHandler.HandleAsync(new ConsultarAdjudicabilidadPostulacionQuery(postulacionDentro1));
            var adjEspera = await adjHandler.HandleAsync(new ConsultarAdjudicabilidadPostulacionQuery(postulacionEspera1));

            adjDentro.Adjudicable.Should().BeTrue();
            adjDentro.MotivoNoAdjudicable.Should().BeNull();
            adjEspera.Adjudicable.Should().BeFalse();
            adjEspera.MotivoNoAdjudicable.Should().Be("FUERA_DE_CUPO_EN_LISTA_DE_ESPERA");
        }

        await using (var contextoBloqueos = _fixture.CrearContexto())
        {
            var confirmarHandler = CrearConfirmarHandler(contextoBloqueos, coordinadorId, fechaConfirmacionUtc.AddMinutes(10), disponibilidadClient, proveedorMonto);
            await FluentActions.Awaiting(() => confirmarHandler.HandleAsync(
                    new ConfirmarRankingConvocatoriaCommand(convocatoriaId, ConfirmarConAdvertenciaDiscrepancias: true)))
                .Should().ThrowAsync<RankingYaConfirmadoException>();

            var revisarHandler = new RevisarDiscrepanciaConsolidacionCommandHandler(
                new UsuarioActualFijo(coordinadorId),
                new ResultadoConsolidadoRepository(contextoBloqueos),
                contextoBloqueos,
                new RevisarDiscrepanciaConsolidacionCommandValidator(),
                new FakeTimeProvider(fechaConfirmacionUtc.AddMinutes(10)));
            await FluentActions.Awaiting(() => revisarHandler.HandleAsync(
                    new RevisarDiscrepanciaConsolidacionCommand(postulacionDentro2ConAlerta, "Intento de revisión posterior a la confirmación.")))
                .Should().ThrowAsync<RankingYaConfirmadoException>();
        }
    }

    // HU 9.2 (RF-09): Las restricciones CHECK de confirmación de ranking en PostgreSQL rechazan clasificaciones, rangos y estados incoherentes.
    [Theory]
    [MemberData(nameof(CasosViolacionCheckRanking))]
    public async Task InsertarFilaDirecta_CuandoViolaCheckDeConfirmacionRanking_RechazaConCheckViolationEsperada(
        string estado,
        int? posicion,
        decimal? monto,
        string? clasificacion,
        bool conFechaConfirmacion,
        bool conConfirmador,
        string nombreCheckEsperado)
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var actorId = UuidV7.Nuevo();
        DateTimeOffset? fechaConfirmacion = conFechaConfirmacion ? _fechaBaseUtc : null;
        Guid? confirmadoPor = conConfirmador ? actorId : null;
        await using var contextoSql = _fixture.CrearContexto();

        // Act
        var accion = () => InsertarFilaDirectaAsync(
            contextoSql,
            convocatoriaId,
            UuidV7.Nuevo(),
            actorId,
            estado,
            posicion,
            monto,
            clasificacion,
            fechaConfirmacion,
            confirmadoPor);

        // Assert
        var pgEx = (await accion.Should().ThrowAsync<PostgresException>()).Which;
        pgEx.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
        pgEx.ConstraintName.Should().Be(nombreCheckEsperado);
    }

    // HU 9.2 (RF-09): El índice único parcial ux_resultados_consolidados_ranking_convocatoria_posicion permite múltiples NULL en PROVISIONAL y rechaza posición duplicada con 409.
    [Fact]
    public async Task IndiceUnicoParcialPosicion_AlConfirmarPosicionDuplicada_PermiteMultiplesNullYRechazaDuplicadoCon409()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var actorId = UuidV7.Nuevo();

        await using (var contextoSql = _fixture.CrearContexto())
        {
            await InsertarFilaDirectaAsync(contextoSql, convocatoriaId, UuidV7.Nuevo(), actorId, "PROVISIONAL", null, null, null, null, null);
            await InsertarFilaDirectaAsync(contextoSql, convocatoriaId, UuidV7.Nuevo(), actorId, "PROVISIONAL", null, null, null, null, null);
        }

        await using (var contextoPos1 = _fixture.CrearContexto())
        {
            var r1 = CrearResultadoProvisional(convocatoriaId, UuidV7.Nuevo(), 95.00m, _fechaBaseUtc, actorId);
            r1.ConfirmarRanking(1, 1200.00m, ClasificacionRanking.DentroDeCupo, _fechaBaseUtc.AddMinutes(5), actorId);
            contextoPos1.ResultadosConsolidadosRanking.Add(r1);
            await contextoPos1.GuardarCambiosAsync();
        }

        // Act
        await using var contextoDuplicada = _fixture.CrearContexto();
        var rDuplicado = CrearResultadoProvisional(convocatoriaId, UuidV7.Nuevo(), 92.00m, _fechaBaseUtc, actorId);
        rDuplicado.ConfirmarRanking(1, 1200.00m, ClasificacionRanking.DentroDeCupo, _fechaBaseUtc.AddMinutes(6), actorId);
        contextoDuplicada.ResultadosConsolidadosRanking.Add(rDuplicado);
        var accion = () => contextoDuplicada.GuardarCambiosAsync();

        // Assert
        var ex = (await accion.Should().ThrowAsync<ExcepcionConflictoConcurrencia>()).Which;
        ex.Codigo.Should().Be(ExcepcionConflictoConcurrencia.CodigoRestriccionUnicidad);
        ex.EstadoHttp.Should().Be(409);
    }

    // HU 9.2 (RF-09): Dos coordinadores confirmando simultáneamente desde dos DbContext ejecutan una confirmación atómica y rechazan la otra con 409.
    [Fact]
    public async Task ConcurrenciaConfirmacionRanking_ConDosCoordinadoresSimultaneos_EjecutaUnaConfirmacionYRechazaSegundaCon409()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var coordinadorA = UuidV7.Nuevo();
        var coordinadorB = UuidV7.Nuevo();

        await using (var contextoSemilla = _fixture.CrearContexto())
        {
            contextoSemilla.ResultadosConsolidadosRanking.AddRange(
                CrearResultadoProvisional(convocatoriaId, UuidV7.Nuevo(), 95.00m, _fechaBaseUtc.AddMinutes(1), coordinadorA),
                CrearResultadoProvisional(convocatoriaId, UuidV7.Nuevo(), 85.00m, _fechaBaseUtc.AddMinutes(2), coordinadorA));
            await contextoSemilla.GuardarCambiosAsync();
        }

        var cargadoA = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cargadoB = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var barreraLectura = Task.WhenAll(cargadoA.Task, cargadoB.Task);

        // Act
        var tareaA = Task.Run(() => IntentarConfirmarConcurrenteAsync(
            convocatoriaId,
            coordinadorA,
            1500.00m,
            _fechaBaseUtc.AddMinutes(10),
            cargadoA,
            barreraLectura));
        var tareaB = Task.Run(() => IntentarConfirmarConcurrenteAsync(
            convocatoriaId,
            coordinadorB,
            1800.00m,
            _fechaBaseUtc.AddMinutes(11),
            cargadoB,
            barreraLectura));

        var resultados = await Task.WhenAll(tareaA, tareaB);

        // Assert
        resultados.Count(r => r.Exito).Should().Be(1);
        resultados.Count(r => r.ConflictoConcurrencia409).Should().Be(1);

        var ganadorId = resultados.Single(r => r.Exito).CoordinadorId;
        await using var contextoVerificar = _fixture.CrearContexto();
        var persistidos = await new RankingConvocatoriaRepository(contextoVerificar)
            .ListarPorConvocatoriaAsync(convocatoriaId);

        persistidos.Should().HaveCount(2);
        persistidos.Should().OnlyContain(r =>
            r.EstadoConfirmacionRanking == EstadoRanking.Confirmado
            && r.ConfirmadoPorUsuarioId == ganadorId
            && r.Version == 2);
        persistidos[0].PosicionRanking.Should().Be(1);
        persistidos[0].Clasificacion.Should().Be(ClasificacionRanking.DentroDeCupo);
        persistidos[1].PosicionRanking.Should().Be(2);
        persistidos[1].Clasificacion.Should().Be(ClasificacionRanking.ListaDeEspera);
    }

    // HU 9.2 (RF-09): RankingConvocatoriaRepository y ConsultaEstadoEvaluacionesConvocatoriaRepository rechazan parámetros nulos o vacíos.
    [Fact]
    public async Task RepositoriosRanking_ConArgumentosInvalidos_LanzanExcepcionesDeContrato()
    {
        // Arrange
        var ctorRankingNulo = () => new RankingConvocatoriaRepository(null!);
        var ctorEstadoNulo = () => new ConsultaEstadoEvaluacionesConvocatoriaRepository(null!);
        await using var contexto = _fixture.CrearContexto();
        var repoRanking = new RankingConvocatoriaRepository(contexto);
        var repoEstado = new ConsultaEstadoEvaluacionesConvocatoriaRepository(contexto);

        // Act & Assert
        ctorRankingNulo.Should().Throw<ArgumentNullException>();
        ctorEstadoNulo.Should().Throw<ArgumentNullException>();
        await FluentActions.Awaiting(() => repoRanking.ListarPorConvocatoriaAsync(Guid.Empty))
            .Should().ThrowAsync<ArgumentException>();
        await FluentActions.Awaiting(() => repoRanking.ListarParaConfirmarPorConvocatoriaAsync(Guid.Empty))
            .Should().ThrowAsync<ArgumentException>();
        await FluentActions.Awaiting(() => repoEstado.ExistenEvaluacionesPendientesOSinConsolidarAsync(Guid.Empty))
            .Should().ThrowAsync<ArgumentException>();
    }

    public static TheoryData<string, int?, decimal?, string?, bool, bool, string>
        CasosViolacionCheckRanking() => new()
    {
        { "CONFIRMADO", 1, 1000.00m, "FUERA_CATALOGO", true, true, "ck_resultados_consolidados_clasificacion_valida" },
        { "CONFIRMADO", 0, 1000.00m, "DENTRO_DE_CUPO", true, true, "ck_resultados_consolidados_ranking_campos_rango" },
        { "CONFIRMADO", 1, 0.00m, "DENTRO_DE_CUPO", true, true, "ck_resultados_consolidados_ranking_campos_rango" },
        { "PROVISIONAL", 1, null, null, false, false, "ck_resultados_consolidados_confirmacion_coherente" },
        { "CONFIRMADO", 1, 1000.00m, "DENTRO_DE_CUPO", false, true, "ck_resultados_consolidados_confirmacion_coherente" }
    };

    private async Task<(bool Exito, bool ConflictoConcurrencia409, Guid CoordinadorId)> IntentarConfirmarConcurrenteAsync(
        Guid convocatoriaId,
        Guid coordinadorId,
        decimal montoEstimado,
        DateTimeOffset fechaConfirmacion,
        TaskCompletionSource senalCargado,
        Task barreraLectura)
    {
        await using var contexto = _fixture.CrearContexto();
        var filas = await new RankingConvocatoriaRepository(contexto)
            .ListarParaConfirmarPorConvocatoriaAsync(convocatoriaId);

        senalCargado.TrySetResult();
        await barreraLectura.WaitAsync(TimeSpan.FromSeconds(10));

        filas[0].ConfirmarRanking(1, montoEstimado, ClasificacionRanking.DentroDeCupo, fechaConfirmacion, coordinadorId);
        filas[1].ConfirmarRanking(2, montoEstimado, ClasificacionRanking.ListaDeEspera, fechaConfirmacion, coordinadorId);

        try
        {
            await contexto.GuardarCambiosAsync();
            return (true, false, coordinadorId);
        }
        catch (ExcepcionConflictoConcurrencia ex) when (ex.EstadoHttp == 409 && ex.Codigo == ExcepcionConflictoConcurrencia.CodigoError)
        {
            return (false, true, coordinadorId);
        }
    }

    private static Task<int> InsertarFilaDirectaAsync(
        PostulacionesDbContext contextoSql,
        Guid convocatoriaId,
        Guid postulacionId,
        Guid actorId,
        string estado,
        int? posicion,
        decimal? monto,
        string? clasificacion,
        DateTimeOffset? fechaConfirmacion,
        Guid? confirmadoPor)
        => contextoSql.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO postulaciones.resultados_consolidados_ranking
                (id, convocatoria_id, postulacion_id, excepcion_evaluador_unico, justificacion_evaluador_unico,
                 autorizador_excepcion_id, cantidad_evaluaciones_validas, puntaje_consolidado,
                 diferencia_entre_evaluadores, umbral_discrepancia_aplicado, alerta_discrepancia,
                 discrepancia_revisada, comentario_revision_discrepancia, revisado_por_usuario_id,
                 fecha_revision_discrepancia, estado_confirmacion_ranking, fecha_consolidacion,
                 posicion_ranking, monto_estimado_beca, clasificacion, fecha_confirmacion_ranking,
                 confirmado_por_usuario_id, fecha_creacion, usuario_creacion_id,
                 fecha_ultima_modificacion, usuario_modificacion_id, version)
            VALUES
                ({UuidV7.Nuevo()}, {convocatoriaId}, {postulacionId}, {false}, {(string?)null},
                 {(Guid?)null}, {2}, {88.00m},
                 {4.00m}, {20.00m}, {false},
                 {false}, {(string?)null}, {(Guid?)null},
                 {(DateTimeOffset?)null}, {estado}, {_fechaBaseUtc},
                 {posicion}, {monto}, {clasificacion}, {fechaConfirmacion},
                 {confirmadoPor}, {_fechaBaseUtc}, {actorId},
                 {_fechaBaseUtc}, {actorId}, {1})
            """);

    private static ResultadoConsolidadoRanking CrearResultadoProvisional(
        Guid convocatoriaId,
        Guid postulacionId,
        decimal puntajeConsolidado,
        DateTimeOffset fechaConsolidacion,
        Guid actorId,
        bool alertaDiscrepancia = false)
        => ResultadoConsolidadoRanking.Crear(
            new ResultadoCalculoConsolidacion(
                convocatoriaId: convocatoriaId,
                postulacionId: postulacionId,
                excepcionEvaluadorUnico: false,
                justificacionEvaluadorUnico: null,
                autorizadorExcepcionId: null,
                cantidadEvaluacionesValidas: 2,
                puntajeConsolidado: puntajeConsolidado,
                diferenciaEntreEvaluadores: alertaDiscrepancia ? 28.00m : 6.00m,
                umbralDiscrepanciaAplicado: 20.00m,
                alertaDiscrepancia: alertaDiscrepancia),
            fechaConsolidacion,
            actorId);

    private static IDisponibilidadRankingClient CrearStubDisponibilidad(
        Guid convocatoriaId,
        Guid programaId,
        int cuposAsignados,
        int cuposDisponibles,
        decimal presupuestoBruto,
        decimal presupuestoRenovaciones)
    {
        var cliente = Substitute.For<IDisponibilidadRankingClient>();
        cliente.ObtenerDisponibilidadPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(new DisponibilidadProgramaRanking(
                convocatoriaId,
                programaId,
                cuposAsignados,
                cuposDisponibles,
                presupuestoBruto,
                presupuestoRenovaciones,
                moneda: "USD"));
        return cliente;
    }

    private static IProveedorMontoEstimadoBeca CrearStubMontos(
        Guid convocatoriaId,
        Guid programaId,
        IReadOnlyDictionary<Guid, decimal> montos)
    {
        var proveedor = Substitute.For<IProveedorMontoEstimadoBeca>();
        proveedor.ObtenerMontosEstimadosPorPostulacionAsync(
                convocatoriaId,
                programaId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>())
            .Returns(montos);
        return proveedor;
    }

    private static ConfirmarRankingConvocatoriaCommandHandler CrearConfirmarHandler(
        PostulacionesDbContext contexto,
        Guid coordinadorId,
        DateTimeOffset instanteConfirmacion,
        IDisponibilidadRankingClient disponibilidadClient,
        IProveedorMontoEstimadoBeca proveedorMonto)
    {
        var timeProvider = new FakeTimeProvider(instanteConfirmacion);
        return new ConfirmarRankingConvocatoriaCommandHandler(
            new UsuarioActualFijo(coordinadorId),
            new RankingConvocatoriaRepository(contexto),
            new ConsultaEstadoEvaluacionesConvocatoriaRepository(contexto),
            new ConvocatoriaEvaluacionCerradaFija(timeProvider),
            disponibilidadClient,
            proveedorMonto,
            new GeneradorListaEsperaRankingAdapter(new EntradaListaEsperaRepository(contexto)),
            contexto,
            new ConfirmarRankingConvocatoriaCommandValidator(),
            timeProvider);
    }

    private sealed class ConvocatoriaEvaluacionCerradaFija(TimeProvider timeProvider) : IConvocatoriaEvaluacionClient
    {
        public Task<VentanaRevisionConvocatoria?> ObtenerVentanaRevisionAsync(
            Guid convocatoriaId,
            CancellationToken cancellationToken = default)
        {
            var ahora = timeProvider.GetUtcNow();
            return Task.FromResult<VentanaRevisionConvocatoria?>(
                new VentanaRevisionConvocatoria(
                    convocatoriaId,
                    EstadoConvocatoriaExterna.Cerrada,
                    ahora.AddDays(-15),
                    ahora.AddMinutes(-5)));
        }
    }

    private sealed class UsuarioActualFijo(Guid usuarioId) : IUsuarioActual
    {
        public Guid UsuarioId { get; } = usuarioId;

        public bool EstaAutenticado => true;
    }
}
