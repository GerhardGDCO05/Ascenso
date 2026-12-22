using Ascenso.Postulaciones.Application.Consolidacion.Comandos.ConfirmarRankingConvocatoria;
using Ascenso.Postulaciones.Application.Consolidacion.Comandos.ResolverCasoLimiteRanking;
using Ascenso.Postulaciones.Application.Consolidacion.Consultas.ObtenerRankingConvocatoria;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Application.ListaEspera.Interfaces;
using Ascenso.Postulaciones.Domain.Comites.Agregados;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Consolidacion.Agregados;
using Ascenso.Postulaciones.Domain.Consolidacion.ObjetosValor;
using Ascenso.Postulaciones.Domain.Consolidacion.Servicios;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Evaluaciones.ObjetosValor;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Infrastructure;
using Ascenso.Postulaciones.Infrastructure.Adapters;
using Ascenso.Postulaciones.Infrastructure.Persistence;
using Ascenso.Postulaciones.Infrastructure.Persistence.Repositorios;
using Ascenso.Postulaciones.IntegrationTests.Compartido;
using Ascenso.Postulaciones.IntegrationTests.Persistencia;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using NSubstitute;

namespace Ascenso.Postulaciones.IntegrationTests.RF10_CasosLimiteYListaEspera;

// RF-10 (HU 10.1): Persistencia real en PostgreSQL (Testcontainers) de resolución de casos límite — ConsultaJefaturaComiteRepository, empate/presupuesto, confirmación atómica, CHECK y concurrencia C1.
[Collection(ColeccionPostgreSql.Nombre)]
public sealed class CasosLimitePostgreSqlTests
{
    private static readonly DateTimeOffset _fechaBaseUtc = new(2026, 11, 26, 14, 0, 0, TimeSpan.Zero);

    private readonly PostgreSqlFixture _fixture;

    public CasosLimitePostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    // HU 10.1 (RF-10 / RF-06): ConsultaJefaturaComiteRepository evalúa jefatura activa contra postulaciones.comites_evaluadores con AsNoTracking.
    [Fact]
    public async Task ConsultaJefaturaComite_ContraPostgreSqlReal_RetornaTrueSoloParaJefaturaDeComiteActivoDeConvocatoria()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var otraConvocatoriaId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var jefaturaActivaId = UuidV7.Nuevo();
        var miembroRegularId = UuidV7.Nuevo();
        var jefaturaInactivaId = UuidV7.Nuevo();

        var comiteActivo = ComiteEvaluador.Crear(
            UuidV7.Nuevo(),
            convocatoriaId,
            "Comité Activo Convocatoria",
            jefaturaActivaId,
            _fechaBaseUtc,
            coordinadorId);
        comiteActivo.AgregarMiembro(miembroRegularId, TipoEvaluador.Interno, _fechaBaseUtc.AddMinutes(2), coordinadorId);

        var comiteOtraConvocatoria = ComiteEvaluador.Crear(
            UuidV7.Nuevo(),
            otraConvocatoriaId,
            "Comité Otra Convocatoria",
            jefaturaActivaId,
            _fechaBaseUtc,
            coordinadorId);

        var comiteInactivo = ComiteEvaluador.Crear(
            UuidV7.Nuevo(),
            convocatoriaId,
            "Comité Inactivo Convocatoria",
            jefaturaInactivaId,
            _fechaBaseUtc,
            coordinadorId);

        await using (var contextoSemilla = _fixture.CrearContexto())
        {
            contextoSemilla.ComitesEvaluadores.AddRange(comiteActivo, comiteOtraConvocatoria, comiteInactivo);
            await contextoSemilla.GuardarCambiosAsync();

            await contextoSemilla.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE postulaciones.comites_evaluadores
                SET activo = false
                WHERE id = {comiteInactivo.Id}
                """);
        }

        // Act
        await using var contextoConsulta = _fixture.CrearContexto();
        var repositorio = new ConsultaJefaturaComiteRepository(contextoConsulta);

        var esJefaturaActiva = await repositorio.EsJefaturaActivaEnConvocatoriaAsync(convocatoriaId, jefaturaActivaId);
        var esMiembroRegular = await repositorio.EsJefaturaActivaEnConvocatoriaAsync(convocatoriaId, miembroRegularId);
        var esOtraConvocatoria = await repositorio.EsJefaturaActivaEnConvocatoriaAsync(otraConvocatoriaId, miembroRegularId);
        var esComiteInactivo = await repositorio.EsJefaturaActivaEnConvocatoriaAsync(convocatoriaId, jefaturaInactivaId);

        // Assert
        esJefaturaActiva.Should().BeTrue();
        esMiembroRegular.Should().BeFalse();
        esOtraConvocatoria.Should().BeFalse();
        esComiteInactivo.Should().BeFalse();
        contextoConsulta.ChangeTracker.Entries().Should().BeEmpty();
    }

    // HU 10.1 (RF-10 / RF-06): ConsultaJefaturaComiteRepository valida argumentos de contrato y se registra como Scoped en DI.
    [Fact]
    public async Task ConsultaJefaturaComite_ConArgumentosInvalidosYRegistroDi_ValidaContratoYResuelveScoped()
    {
        // Arrange
        var ctorNulo = () => new ConsultaJefaturaComiteRepository(null!);
        await using var contexto = _fixture.CrearContexto();
        var repositorio = new ConsultaJefaturaComiteRepository(contexto);
        var servicios = new ServiceCollection();
        servicios.AgregarInfraestructuraPostulaciones(PostulacionesDbContextFactory.CadenaConexionPorDefecto);

        // Act
        using var proveedor = servicios.BuildServiceProvider();
        using var scope = proveedor.CreateScope();
        var resuelto = scope.ServiceProvider.GetRequiredService<IConsultaJefaturaComiteRepository>();

        // Assert
        ctorNulo.Should().Throw<ArgumentNullException>();
        await FluentActions.Awaiting(() => repositorio.EsJefaturaActivaEnConvocatoriaAsync(Guid.Empty, UuidV7.Nuevo()))
            .Should().ThrowAsync<ArgumentException>();
        await FluentActions.Awaiting(() => repositorio.EsJefaturaActivaEnConvocatoriaAsync(UuidV7.Nuevo(), Guid.Empty))
            .Should().ThrowAsync<ArgumentException>();
        servicios.Should().Contain(d =>
            d.ServiceType == typeof(IConsultaJefaturaComiteRepository)
            && d.ImplementationType == typeof(ConsultaJefaturaComiteRepository)
            && d.Lifetime == ServiceLifetime.Scoped);
        resuelto.Should().BeOfType<ConsultaJefaturaComiteRepository>();
    }

    // HU 10.1 (RF-10 / RN-POS-08): Empate por cupo resuelto por COORDINADOR_PROGRAMA y por jefatura de comité real persiste trazabilidad completa y rechaza miembro regular con 403.
    [Fact]
    public async Task ResolverEmpatePorCupo_PorCoordinadorYJefaturaReal_PersisteDecisionYRechazaMiembroRegularCon403()
    {
        // Arrange — Escenario 1: Coordinador de programa
        var convocatoriaCoordId = UuidV7.Nuevo();
        var programaCoordId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var p1Coord = UuidV7.Nuevo();
        var p2Coord = UuidV7.Nuevo();
        var p3Coord = UuidV7.Nuevo();

        await using (var contextoSemilla = _fixture.CrearContexto())
        {
            contextoSemilla.ResultadosConsolidadosRanking.AddRange(
                CrearResultadoProvisional(convocatoriaCoordId, p1Coord, 95.00m, _fechaBaseUtc.AddMinutes(1), coordinadorId),
                CrearResultadoProvisional(convocatoriaCoordId, p2Coord, 88.00m, _fechaBaseUtc.AddMinutes(2), coordinadorId),
                CrearResultadoProvisional(convocatoriaCoordId, p3Coord, 88.00m, _fechaBaseUtc.AddMinutes(3), coordinadorId));
            await contextoSemilla.GuardarCambiosAsync();
        }

        var disponibilidadCoord = CrearStubDisponibilidad(convocatoriaCoordId, programaCoordId, cupos: 2, presupuesto: 10000.00m);
        var montosCoord = CrearStubMontos(convocatoriaCoordId, programaCoordId, new Dictionary<Guid, decimal>
        {
            [p1Coord] = 1500.00m,
            [p2Coord] = 1500.00m,
            [p3Coord] = 1500.00m
        });

        // Act — 1. Coordinador resuelve empate por cupo
        var instanteDecisionCoord = _fechaBaseUtc.AddHours(1);
        await using (var contextoResolverCoord = _fixture.CrearContexto())
        {
            var handler = CrearResolverHandler(
                contextoResolverCoord,
                coordinadorId,
                ResolverCasoLimiteRankingCommandHandler.PermisoEvaluacionesConsolidar,
                instanteDecisionCoord,
                disponibilidadCoord,
                montosCoord);

            var dto = await handler.HandleAsync(new ResolverCasoLimiteRankingCommand(
                convocatoriaCoordId,
                [p3Coord],
                "  Desempate por coordinador basado en mayor producción científica verificada.  "));

            dto.TieneEmpateEnLineaDeCorte.Should().BeFalse();
            dto.TieneCasoLimiteActivo.Should().BeFalse();
            dto.TieneCasoLimiteResuelto.Should().BeTrue();
            dto.TotalDentroDeCupo.Should().Be(2);
            dto.TotalListaDeEspera.Should().Be(1);
            dto.Elementos.Items.Select(e => (e.PostulacionId, e.PosicionRanking, e.Clasificacion, e.SeleccionadoEnCasoLimite))
                .Should().Equal(
                    (p1Coord, 1, "DENTRO_DE_CUPO", null),
                    (p3Coord, 2, "DENTRO_DE_CUPO", true),
                    (p2Coord, 3, "LISTA_DE_ESPERA", false));
        }

        // Assert — 1. Verificar persistencia de la resolución por coordinador
        await using (var contextoVerificarCoord = _fixture.CrearContexto())
        {
            var filas = await new RankingConvocatoriaRepository(contextoVerificarCoord)
                .ListarPorConvocatoriaAsync(convocatoriaCoordId);

            var filaGanadora = filas.Single(f => f.PostulacionId == p3Coord);
            filaGanadora.TipoCasoLimite.Should().Be(TipoCasoLimite.EmpatePorCupo);
            filaGanadora.SeleccionadoEnCasoLimite.Should().BeTrue();
            filaGanadora.JustificacionDesempateCasoLimite.Should().Be("Desempate por coordinador basado en mayor producción científica verificada.");
            filaGanadora.DecididoPorUsuarioId.Should().Be(coordinadorId);
            filaGanadora.FechaDecisionCasoLimite.Should().Be(instanteDecisionCoord);
            filaGanadora.Version.Should().Be(2);

            var filaNoSeleccionada = filas.Single(f => f.PostulacionId == p2Coord);
            filaNoSeleccionada.TipoCasoLimite.Should().Be(TipoCasoLimite.EmpatePorCupo);
            filaNoSeleccionada.SeleccionadoEnCasoLimite.Should().BeFalse();
            filaNoSeleccionada.DecididoPorUsuarioId.Should().Be(coordinadorId);
            filaNoSeleccionada.Version.Should().Be(2);
        }

        // Arrange — Escenario 2: Jefatura de comité real vs miembro regular
        var convocatoriaComiteId = UuidV7.Nuevo();
        var programaComiteId = UuidV7.Nuevo();
        var jefaturaId = UuidV7.Nuevo();
        var miembroRegularId = UuidV7.Nuevo();
        var p1Comite = UuidV7.Nuevo();
        var p2Comite = UuidV7.Nuevo();

        var comite = ComiteEvaluador.Crear(
            programaComiteId,
            convocatoriaComiteId,
            "Comité Evaluador PostgreSQL Caso Límite",
            jefaturaId,
            _fechaBaseUtc,
            coordinadorId);
        comite.AgregarMiembro(miembroRegularId, TipoEvaluador.Interno, _fechaBaseUtc.AddMinutes(5), coordinadorId);

        await using (var contextoSemillaComite = _fixture.CrearContexto())
        {
            contextoSemillaComite.ComitesEvaluadores.Add(comite);
            contextoSemillaComite.ResultadosConsolidadosRanking.AddRange(
                CrearResultadoProvisional(convocatoriaComiteId, p1Comite, 90.00m, _fechaBaseUtc.AddMinutes(10), coordinadorId),
                CrearResultadoProvisional(convocatoriaComiteId, p2Comite, 90.00m, _fechaBaseUtc.AddMinutes(11), coordinadorId));
            await contextoSemillaComite.GuardarCambiosAsync();
        }

        var disponibilidadComite = CrearStubDisponibilidad(convocatoriaComiteId, programaComiteId, cupos: 1, presupuesto: 5000.00m);
        var montosComite = CrearStubMontos(convocatoriaComiteId, programaComiteId, new Dictionary<Guid, decimal>
        {
            [p1Comite] = 1500.00m,
            [p2Comite] = 1500.00m
        });

        // Act & Assert — 2.a Miembro regular es rechazado con 403 PERMISO_DENEGADO
        await using (var contextoMiembroRegular = _fixture.CrearContexto())
        {
            var handlerMiembro = CrearResolverHandler(
                contextoMiembroRegular,
                miembroRegularId,
                "evaluaciones:calificar",
                _fechaBaseUtc.AddHours(2),
                disponibilidadComite,
                montosComite);

            var accionMiembro = () => handlerMiembro.HandleAsync(new ResolverCasoLimiteRankingCommand(
                convocatoriaComiteId,
                [p1Comite],
                "Intento de resolución por miembro regular sin jefatura."));

            var exPermiso = (await accionMiembro.Should().ThrowAsync<PermisoDenegadoResolucionCasoLimiteException>()).Which;
            exPermiso.Codigo.Should().Be(PermisoDenegadoResolucionCasoLimiteException.CodigoError);
            exPermiso.EstadoHttp.Should().Be(403);
        }

        // Act & Assert — 2.b Jefatura activa del comité resuelve exitosamente
        await using (var contextoJefatura = _fixture.CrearContexto())
        {
            var handlerJefatura = CrearResolverHandler(
                contextoJefatura,
                jefaturaId,
                "evaluaciones:calificar",
                _fechaBaseUtc.AddHours(2),
                disponibilidadComite,
                montosComite);

            var dtoJefatura = await handlerJefatura.HandleAsync(new ResolverCasoLimiteRankingCommand(
                convocatoriaComiteId,
                [p2Comite],
                "Resolución oficial emitida por la jefatura activa del comité evaluador."));

            dtoJefatura.TieneEmpateEnLineaDeCorte.Should().BeFalse();
            dtoJefatura.TieneCasoLimiteResuelto.Should().BeTrue();
            dtoJefatura.Elementos.Items.Single(e => e.PostulacionId == p2Comite).DecididoPorUsuarioId.Should().Be(jefaturaId);
        }
    }

    // HU 10.1 (RF-10 / RN-POS-08): Caso límite presupuestario detecta candidato elegible y al resolver preserva orden de mérito en lista de espera.
    [Fact]
    public async Task ResolverCasoLimitePresupuestario_ContraPostgreSqlReal_PreservaOrdenDeMeritoEnListaDeEspera()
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
                CrearResultadoProvisional(convocatoriaId, p1, 94.00m, _fechaBaseUtc.AddMinutes(1), coordinadorId),
                CrearResultadoProvisional(convocatoriaId, p2, 89.00m, _fechaBaseUtc.AddMinutes(2), coordinadorId),
                CrearResultadoProvisional(convocatoriaId, p3, 80.00m, _fechaBaseUtc.AddMinutes(3), coordinadorId));
            await contextoSemilla.GuardarCambiosAsync();
        }

        var disponibilidadClient = CrearStubDisponibilidad(convocatoriaId, programaId, cupos: 5, presupuesto: 2500.00m);
        var proveedorMonto = CrearStubMontos(convocatoriaId, programaId, new Dictionary<Guid, decimal>
        {
            [p1] = 2000.00m,
            [p2] = 2000.00m,
            [p3] = 400.00m
        });

        // Act — 1. Consulta previa detecta CASO_LIMITE_PRESUPUESTARIO activo
        await using (var contextoConsultaPrevia = _fixture.CrearContexto())
        {
            var obtenerHandler = new ObtenerRankingConvocatoriaQueryHandler(
                new RankingConvocatoriaRepository(contextoConsultaPrevia),
                disponibilidadClient,
                proveedorMonto,
                new ObtenerRankingConvocatoriaQueryValidator());

            var previo = await obtenerHandler.HandleAsync(new ObtenerRankingConvocatoriaQuery(convocatoriaId));
            previo.TieneEmpateEnLineaDeCorte.Should().BeFalse();
            previo.TieneCasoLimiteActivo.Should().BeTrue();
            previo.TipoCasoLimiteActivo.Should().Be("CASO_LIMITE_PRESUPUESTARIO");
            previo.PresupuestoDisponibleEnCasoLimite.Should().Be(500.00m);
            previo.PostulacionesEnCasoLimiteActivo.Should().Equal(p3);
            previo.TotalDentroDeCupo.Should().Be(1);
            previo.TotalListaDeEspera.Should().Be(2);
        }

        // Act — 2. Resolver seleccionando p3
        await using var contextoResolver = _fixture.CrearContexto();
        var resolverHandler = CrearResolverHandler(
            contextoResolver,
            coordinadorId,
            ResolverCasoLimiteRankingCommandHandler.PermisoEvaluacionesConsolidar,
            _fechaBaseUtc.AddHours(1),
            disponibilidadClient,
            proveedorMonto);

        var resuelto = await resolverHandler.HandleAsync(new ResolverCasoLimiteRankingCommand(
            convocatoriaId,
            [p3],
            "Se adjudica saldo presupuestario remanente de $500.00 a la postulación elegible de $400.00."));

        // Assert
        resuelto.TieneCasoLimiteActivo.Should().BeFalse();
        resuelto.TieneCasoLimiteResuelto.Should().BeTrue();
        resuelto.TotalDentroDeCupo.Should().Be(2);
        resuelto.TotalListaDeEspera.Should().Be(1);
        resuelto.MontoTotalDentroDeCupo.Should().Be(2400.00m);
        resuelto.Elementos.Items.Select(e => (e.PostulacionId, e.PosicionRanking, e.Clasificacion, e.TipoCasoLimite, e.SeleccionadoEnCasoLimite))
            .Should().Equal(
                (p1, 1, "DENTRO_DE_CUPO", null, null),
                (p2, 2, "LISTA_DE_ESPERA", null, null),
                (p3, 3, "DENTRO_DE_CUPO", "CASO_LIMITE_PRESUPUESTARIO", true));
    }

    // HU 10.1 (RF-10 / RN-POS-08): Garantiza inalterabilidad (409), re-bloqueo ante menor disponibilidad (422) y confirmación atómica preservando los 5 campos de caso límite.
    [Fact]
    public async Task ConfirmarRankingConCasoLimiteResuelto_ContraPostgreSqlReal_GarantizaInalterabilidadRebloqueoYConfirmacionAtomica()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var programaId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var p1 = UuidV7.Nuevo();
        var p2 = UuidV7.Nuevo();
        var p3 = UuidV7.Nuevo();
        var p4 = UuidV7.Nuevo();

        await using (var contextoSemilla = _fixture.CrearContexto())
        {
            contextoSemilla.ResultadosConsolidadosRanking.AddRange(
                CrearResultadoProvisional(convocatoriaId, p1, 95.00m, _fechaBaseUtc.AddMinutes(1), coordinadorId),
                CrearResultadoProvisional(convocatoriaId, p2, 88.00m, _fechaBaseUtc.AddMinutes(2), coordinadorId),
                CrearResultadoProvisional(convocatoriaId, p3, 88.00m, _fechaBaseUtc.AddMinutes(3), coordinadorId),
                CrearResultadoProvisional(convocatoriaId, p4, 88.00m, _fechaBaseUtc.AddMinutes(4), coordinadorId));
            await contextoSemilla.GuardarCambiosAsync();
        }

        var disponibilidad3Cupos = CrearStubDisponibilidad(convocatoriaId, programaId, cupos: 3, presupuesto: 6000.00m);
        var proveedorMonto = CrearStubMontos(convocatoriaId, programaId, new Dictionary<Guid, decimal>
        {
            [p1] = 1500.00m,
            [p2] = 1500.00m,
            [p3] = 1500.00m,
            [p4] = 1500.00m
        });

        // Act — 1. Resolver empate seleccionando p2 y p3
        var fechaDecision = _fechaBaseUtc.AddMinutes(30);
        await using (var contextoResolver = _fixture.CrearContexto())
        {
            var resolverHandler = CrearResolverHandler(
                contextoResolver,
                coordinadorId,
                ResolverCasoLimiteRankingCommandHandler.PermisoEvaluacionesConsolidar,
                fechaDecision,
                disponibilidad3Cupos,
                proveedorMonto);

            await resolverHandler.HandleAsync(new ResolverCasoLimiteRankingCommand(
                convocatoriaId,
                [p2, p3],
                "Decisión formal e inalterable de desempate en línea de corte."));
        }

        // Assert — 2. Intento de sobrescribir la decisión -> 409 CASO_LIMITE_YA_RESUELTO
        await using (var contextoSobrescribir = _fixture.CrearContexto())
        {
            var resolverHandler = CrearResolverHandler(
                contextoSobrescribir,
                coordinadorId,
                ResolverCasoLimiteRankingCommandHandler.PermisoEvaluacionesConsolidar,
                fechaDecision.AddMinutes(5),
                disponibilidad3Cupos,
                proveedorMonto);

            var sobrescribir = () => resolverHandler.HandleAsync(new ResolverCasoLimiteRankingCommand(
                convocatoriaId,
                [p3, p4],
                "Intento posterior de cambiar el ganador del desempate."));

            var exYaResuelto = (await sobrescribir.Should().ThrowAsync<CasoLimiteYaResueltoException>()).Which;
            exYaResuelto.Codigo.Should().Be(CasoLimiteYaResueltoException.CodigoError);
            exYaResuelto.EstadoHttp.Should().Be(409);
        }

        // Assert — 3. Recálculo mutante sobre entidad cargada desde PostgreSQL -> 409 CASO_LIMITE_YA_RESUELTO
        await using (var contextoRecalculo = _fixture.CrearContexto())
        {
            var resultadoRastreado = (await new ResultadoConsolidadoRepository(contextoRecalculo)
                .ObtenerParaActualizarPorPostulacionAsync(p2))!;

            var recalcularMutante = () => resultadoRastreado.Recalcular(
                new ResultadoCalculoConsolidacion(
                    convocatoriaId,
                    p2,
                    excepcionEvaluadorUnico: false,
                    justificacionEvaluadorUnico: null,
                    autorizadorExcepcionId: null,
                    cantidadEvaluacionesValidas: 2,
                    puntajeConsolidado: 91.00m,
                    diferenciaEntreEvaluadores: 2.00m,
                    umbralDiscrepanciaAplicado: 20.00m,
                    alertaDiscrepancia: false),
                fechaDecision.AddMinutes(10),
                coordinadorId);

            recalcularMutante.Should().Throw<CasoLimiteYaResueltoException>()
                .Which.Codigo.Should().Be(CasoLimiteYaResueltoException.CodigoError);
        }

        // Assert — 4.a Re-bloqueo con 422 EMPATES_SIN_RESOLVER si bajan cupos a 2
        var disponibilidad2Cupos = CrearStubDisponibilidad(convocatoriaId, programaId, cupos: 2, presupuesto: 6000.00m);
        await using (var contextoRebloqueoEmpate = _fixture.CrearContexto())
        {
            var confirmarHandler = CrearConfirmarHandler(
                contextoRebloqueoEmpate,
                coordinadorId,
                fechaDecision.AddMinutes(12),
                disponibilidad2Cupos,
                proveedorMonto);

            var exEmpate = (await FluentActions.Awaiting(() => confirmarHandler.HandleAsync(new ConfirmarRankingConvocatoriaCommand(convocatoriaId)))
                .Should().ThrowAsync<EmpatesSinResolverEnCorteException>()).Which;
            exEmpate.Codigo.Should().Be(EmpatesSinResolverEnCorteException.CodigoError);
            exEmpate.EstadoHttp.Should().Be(422);
        }

        // Assert — 4.b Re-bloqueo con 422 DECISION_CASO_LIMITE_EXCEDE_DISPONIBILIDAD si baja presupuesto a $2,000.00
        var disponibilidadReducida = CrearStubDisponibilidad(convocatoriaId, programaId, cupos: 3, presupuesto: 2000.00m);
        await using (var contextoRebloqueo = _fixture.CrearContexto())
        {
            var confirmarHandler = CrearConfirmarHandler(
                contextoRebloqueo,
                coordinadorId,
                fechaDecision.AddMinutes(15),
                disponibilidadReducida,
                proveedorMonto);

            var exRebloqueo = (await FluentActions.Awaiting(() => confirmarHandler.HandleAsync(new ConfirmarRankingConvocatoriaCommand(convocatoriaId)))
                .Should().ThrowAsync<DecisionCasoLimiteInvalidaPorDisponibilidadException>()).Which;
            exRebloqueo.Codigo.Should().Be(DecisionCasoLimiteInvalidaPorDisponibilidadException.CodigoError);
            exRebloqueo.EstadoHttp.Should().Be(422);
        }

        // Act — 5. Confirmación atómica PROVISIONAL -> CONFIRMADO
        var fechaConfirmacion = fechaDecision.AddMinutes(20);
        await using (var contextoConfirmar = _fixture.CrearContexto())
        {
            var confirmarHandler = CrearConfirmarHandler(
                contextoConfirmar,
                coordinadorId,
                fechaConfirmacion,
                disponibilidad3Cupos,
                proveedorMonto);

            var confirmado = await confirmarHandler.HandleAsync(new ConfirmarRankingConvocatoriaCommand(convocatoriaId));
            confirmado.EstadoRanking.Should().Be("CONFIRMADO");
            confirmado.TieneCasoLimiteResuelto.Should().BeTrue();
            confirmado.TotalDentroDeCupo.Should().Be(3);
            confirmado.TotalListaDeEspera.Should().Be(1);
        }

        // Assert — 6. Verificar en PostgreSQL que se preservaron intactos los 5 campos de caso límite
        await using var contextoVerificarConfirmado = _fixture.CrearContexto();
        var filas = await new RankingConvocatoriaRepository(contextoVerificarConfirmado)
            .ListarPorConvocatoriaAsync(convocatoriaId);

        var filaGanadora = filas.Single(f => f.PostulacionId == p2);
        filaGanadora.EstadoConfirmacionRanking.Should().Be(EstadoRanking.Confirmado);
        filaGanadora.PosicionRanking.Should().Be(2);
        filaGanadora.Clasificacion.Should().Be(ClasificacionRanking.DentroDeCupo);
        filaGanadora.TipoCasoLimite.Should().Be(TipoCasoLimite.EmpatePorCupo);
        filaGanadora.SeleccionadoEnCasoLimite.Should().BeTrue();
        filaGanadora.JustificacionDesempateCasoLimite.Should().Be("Decisión formal e inalterable de desempate en línea de corte.");
        filaGanadora.DecididoPorUsuarioId.Should().Be(coordinadorId);
        filaGanadora.FechaDecisionCasoLimite.Should().Be(fechaDecision);
        filaGanadora.Version.Should().Be(3);

        var filaNoSeleccionada = filas.Single(f => f.PostulacionId == p4);
        filaNoSeleccionada.EstadoConfirmacionRanking.Should().Be(EstadoRanking.Confirmado);
        filaNoSeleccionada.PosicionRanking.Should().Be(4);
        filaNoSeleccionada.Clasificacion.Should().Be(ClasificacionRanking.ListaDeEspera);
        filaNoSeleccionada.TipoCasoLimite.Should().Be(TipoCasoLimite.EmpatePorCupo);
        filaNoSeleccionada.SeleccionadoEnCasoLimite.Should().BeFalse();
        filaNoSeleccionada.Version.Should().Be(3);
    }

    // HU 10.1 (RF-10): Las restricciones CHECK de caso límite en PostgreSQL respetan lógica trivaluada NULL y orden alfabético sin interceptar checks previos.
    [Theory]
    [MemberData(nameof(CasosViolacionCheckCasoLimite))]
    public async Task InsertarFilaDirecta_CuandoViolaCheckDeCasoLimite_RechazaConCheckViolationEsperada(
        string estado,
        string? tipoCasoLimite,
        bool? seleccionadoCasoLimite,
        string? justificacionCasoLimite,
        bool conDecisor,
        bool conFechaDecision,
        string checkEsperada)
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var actorId = UuidV7.Nuevo();
        Guid? decididoPor = conDecisor ? actorId : null;
        DateTimeOffset? fechaDecision = conFechaDecision ? _fechaBaseUtc : null;
        await using var contextoSql = _fixture.CrearContexto();

        // Act
        var accion = () => InsertarFilaDirectaAsync(
            contextoSql,
            convocatoriaId,
            actorId,
            estado,
            tipoCasoLimite,
            seleccionadoCasoLimite,
            justificacionCasoLimite,
            decididoPor,
            fechaDecision);

        // Assert
        var pgEx = (await accion.Should().ThrowAsync<PostgresException>()).Which;
        pgEx.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
        pgEx.ConstraintName.Should().Be(checkEsperada);
    }

    // HU 10.1 (RF-10 / C1): Dos decisores resolviendo simultáneamente desde dos DbContext ejecutan una resolución atómica y rechazan la segunda con 409.
    [Fact]
    public async Task ConcurrenciaResolucionCasoLimiteC1_ConDosDecisoresSimultaneos_AplicaUnaResolucionYRechazaSegundaCon409()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var programaId = UuidV7.Nuevo();
        var decisorA = UuidV7.Nuevo();
        var decisorB = UuidV7.Nuevo();
        var p1 = UuidV7.Nuevo();
        var p2 = UuidV7.Nuevo();

        await using (var contextoSemilla = _fixture.CrearContexto())
        {
            contextoSemilla.ResultadosConsolidadosRanking.AddRange(
                CrearResultadoProvisional(convocatoriaId, p1, 90.00m, _fechaBaseUtc.AddMinutes(1), decisorA),
                CrearResultadoProvisional(convocatoriaId, p2, 90.00m, _fechaBaseUtc.AddMinutes(2), decisorA));
            await contextoSemilla.GuardarCambiosAsync();
        }

        var disponibilidad = new DisponibilidadProgramaRanking(
            convocatoriaId,
            programaId,
            cuposAsignadosConvocatoria: 1,
            cuposDisponiblesPrograma: 1,
            presupuestoDisponibleBruto: 5000.00m,
            presupuestoComprometidoRenovaciones: 0.00m,
            moneda: "USD");
        var montos = new Dictionary<Guid, decimal>
        {
            [p1] = 1500.00m,
            [p2] = 1500.00m
        };

        var cargadoA = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cargadoB = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var barreraLectura = Task.WhenAll(cargadoA.Task, cargadoB.Task);

        // Act
        var tareaA = Task.Run(() => IntentarResolverConcurrenteAsync(
            convocatoriaId,
            decisorA,
            p1,
            "Decisión ganadora registrada por el decisor A.",
            _fechaBaseUtc.AddMinutes(10),
            disponibilidad,
            montos,
            cargadoA,
            barreraLectura));
        var tareaB = Task.Run(() => IntentarResolverConcurrenteAsync(
            convocatoriaId,
            decisorB,
            p2,
            "Decisión concurrente conflictiva del decisor B.",
            _fechaBaseUtc.AddMinutes(11),
            disponibilidad,
            montos,
            cargadoB,
            barreraLectura));

        var resultados = await Task.WhenAll(tareaA, tareaB);

        // Assert
        resultados.Count(r => r.Exito).Should().Be(1);
        resultados.Count(r => r.ConflictoConcurrencia409).Should().Be(1);

        var ganador = resultados.Single(r => r.Exito);
        await using var contextoVerificar = _fixture.CrearContexto();
        var persistidos = await new RankingConvocatoriaRepository(contextoVerificar)
            .ListarPorConvocatoriaAsync(convocatoriaId);

        persistidos.Should().HaveCount(2);
        persistidos.Should().OnlyContain(r =>
            r.TipoCasoLimite == TipoCasoLimite.EmpatePorCupo
            && r.DecididoPorUsuarioId == ganador.DecisorId
            && r.Version == 2);
        persistidos.Single(r => r.PostulacionId == ganador.PostulacionSeleccionadaId).SeleccionadoEnCasoLimite.Should().BeTrue();
        persistidos.Single(r => r.PostulacionId != ganador.PostulacionSeleccionadaId).SeleccionadoEnCasoLimite.Should().BeFalse();
    }

    public static TheoryData<string, string?, bool?, string?, bool, bool, string>
        CasosViolacionCheckCasoLimite() => new()
    {
        { "PROVISIONAL", null, null, "Justificación huérfana sin tipo de caso límite.", false, false, "ck_resultados_consolidados_caso_limite_coherente" },
        { "PROVISIONAL", "EMPATE_POR_CUPO", true, "Justificación válida de más de diez caracteres.", false, true, "ck_resultados_consolidados_caso_limite_coherente" },
        { "PROVISIONAL", "EMPATE_POR_PRESUPUESTO", false, "   123456789   ", true, true, "ck_resultados_consolidados_caso_limite_coherente" },
        { "PROVISIONAL", "INVALIDO", null, null, false, false, "ck_resultados_consolidados_tipo_caso_limite_valido" },
        { "INVALIDO", null, null, null, false, false, "ck_resultados_consolidados_estado_valido" }
    };

    private async Task<(bool Exito, bool ConflictoConcurrencia409, Guid DecisorId, Guid PostulacionSeleccionadaId)>
        IntentarResolverConcurrenteAsync(
            Guid convocatoriaId,
            Guid decisorId,
            Guid postulacionSeleccionadaId,
            string justificacion,
            DateTimeOffset fechaDecision,
            DisponibilidadProgramaRanking disponibilidad,
            IReadOnlyDictionary<Guid, decimal> montos,
            TaskCompletionSource senalCargado,
            Task barreraLectura)
    {
        await using var contexto = _fixture.CrearContexto();
        var filas = await new RankingConvocatoriaRepository(contexto)
            .ListarParaConfirmarPorConvocatoriaAsync(convocatoriaId);

        senalCargado.TrySetResult();
        await barreraLectura.WaitAsync(TimeSpan.FromSeconds(10));

        var corte = ServicioCalculoRankingCorte.Calcular(convocatoriaId, filas, montos, disponibilidad);
        ServicioResolucionCasoLimite.AplicarResolucion(
            corte,
            filas,
            [postulacionSeleccionadaId],
            justificacion,
            fechaDecision,
            decisorId);

        try
        {
            await contexto.GuardarCambiosAsync();
            return (true, false, decisorId, postulacionSeleccionadaId);
        }
        catch (ExcepcionConflictoConcurrencia ex) when (ex.EstadoHttp == 409 && ex.Codigo == ExcepcionConflictoConcurrencia.CodigoError)
        {
            return (false, true, decisorId, postulacionSeleccionadaId);
        }
    }

    private static Task<int> InsertarFilaDirectaAsync(
        PostulacionesDbContext contextoSql,
        Guid convocatoriaId,
        Guid actorId,
        string estado,
        string? tipoCasoLimite,
        bool? seleccionadoCasoLimite,
        string? justificacionCasoLimite,
        Guid? decididoPor,
        DateTimeOffset? fechaDecision)
        => contextoSql.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO postulaciones.resultados_consolidados_ranking
                (id, convocatoria_id, postulacion_id, excepcion_evaluador_unico, justificacion_evaluador_unico,
                 autorizador_excepcion_id, cantidad_evaluaciones_validas, puntaje_consolidado,
                 diferencia_entre_evaluadores, umbral_discrepancia_aplicado, alerta_discrepancia,
                 discrepancia_revisada, comentario_revision_discrepancia, revisado_por_usuario_id,
                 fecha_revision_discrepancia, estado_confirmacion_ranking, fecha_consolidacion,
                 posicion_ranking, monto_estimado_beca, clasificacion, fecha_confirmacion_ranking,
                 confirmado_por_usuario_id, tipo_caso_limite, seleccionado_en_caso_limite,
                 justificacion_desempate_caso_limite, decidido_por_usuario_id, fecha_decision_caso_limite,
                 fecha_creacion, usuario_creacion_id, fecha_ultima_modificacion, usuario_modificacion_id, version)
            VALUES
                ({UuidV7.Nuevo()}, {convocatoriaId}, {UuidV7.Nuevo()}, {false}, {(string?)null},
                 {(Guid?)null}, {2}, {88.00m},
                 {4.00m}, {20.00m}, {false},
                 {false}, {(string?)null}, {(Guid?)null},
                 {(DateTimeOffset?)null}, {estado}, {_fechaBaseUtc},
                 {(int?)null}, {(decimal?)null}, {(string?)null}, {(DateTimeOffset?)null},
                 {(Guid?)null}, {tipoCasoLimite}, {seleccionadoCasoLimite},
                 {justificacionCasoLimite}, {decididoPor}, {fechaDecision},
                 {_fechaBaseUtc}, {actorId}, {_fechaBaseUtc}, {actorId}, {1})
            """);

    private static ResultadoConsolidadoRanking CrearResultadoProvisional(
        Guid convocatoriaId,
        Guid postulacionId,
        decimal puntajeConsolidado,
        DateTimeOffset fechaConsolidacion,
        Guid actorId)
        => ResultadoConsolidadoRanking.Crear(
            new ResultadoCalculoConsolidacion(
                convocatoriaId: convocatoriaId,
                postulacionId: postulacionId,
                excepcionEvaluadorUnico: false,
                justificacionEvaluadorUnico: null,
                autorizadorExcepcionId: null,
                cantidadEvaluacionesValidas: 2,
                puntajeConsolidado: puntajeConsolidado,
                diferenciaEntreEvaluadores: 4.00m,
                umbralDiscrepanciaAplicado: 20.00m,
                alertaDiscrepancia: false),
            fechaConsolidacion,
            actorId);

    private static IDisponibilidadRankingClient CrearStubDisponibilidad(
        Guid convocatoriaId,
        Guid programaId,
        int cupos,
        decimal presupuesto)
    {
        var client = Substitute.For<IDisponibilidadRankingClient>();
        client.ObtenerDisponibilidadPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(new DisponibilidadProgramaRanking(
                convocatoriaId,
                programaId,
                cuposAsignadosConvocatoria: cupos,
                cuposDisponiblesPrograma: cupos,
                presupuestoDisponibleBruto: presupuesto,
                presupuestoComprometidoRenovaciones: 0.00m,
                moneda: "USD"));
        return client;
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

    private static ResolverCasoLimiteRankingCommandHandler CrearResolverHandler(
        PostulacionesDbContext contexto,
        Guid usuarioDecisorId,
        string permiso,
        DateTimeOffset instanteDecision,
        IDisponibilidadRankingClient disponibilidadClient,
        IProveedorMontoEstimadoBeca proveedorMonto)
    {
        var reloj = new FakeTimeProvider(instanteDecision);
        return new ResolverCasoLimiteRankingCommandHandler(
            new UsuarioActualFijo(usuarioDecisorId),
            new PermisosUsuarioActualFijo(permiso),
            new ConsultaJefaturaComiteRepository(contexto),
            new VerificadorConflictoInteresDecisor(contexto),
            new RankingConvocatoriaRepository(contexto),
            new ConsultaEstadoEvaluacionesConvocatoriaRepository(contexto),
            new ConvocatoriaEvaluacionCerradaFija(reloj),
            disponibilidadClient,
            proveedorMonto,
            contexto,
            new ResolverCasoLimiteRankingCommandValidator(),
            reloj);
    }

    private static ConfirmarRankingConvocatoriaCommandHandler CrearConfirmarHandler(
        PostulacionesDbContext contexto,
        Guid coordinadorId,
        DateTimeOffset instanteConfirmacion,
        IDisponibilidadRankingClient disponibilidadClient,
        IProveedorMontoEstimadoBeca proveedorMonto)
    {
        var reloj = new FakeTimeProvider(instanteConfirmacion);
        return new ConfirmarRankingConvocatoriaCommandHandler(
            new UsuarioActualFijo(coordinadorId),
            new RankingConvocatoriaRepository(contexto),
            new ConsultaEstadoEvaluacionesConvocatoriaRepository(contexto),
            new ConvocatoriaEvaluacionCerradaFija(reloj),
            disponibilidadClient,
            proveedorMonto,
            Substitute.For<IGeneradorListaEsperaRanking>(),
            contexto,
            new ConfirmarRankingConvocatoriaCommandValidator(),
            reloj);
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

    private sealed class PermisosUsuarioActualFijo(params string[] permisosActivos) : IPermisosUsuarioActual
    {
        public bool TienePermiso(string permiso)
            => permisosActivos.Any(p => string.Equals(p, permiso, StringComparison.OrdinalIgnoreCase));
    }
}
