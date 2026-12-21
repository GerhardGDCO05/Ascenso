using System.Net;
using System.Net.Http.Json;
using Ascenso.Postulaciones.Api.Seguridad;
using Ascenso.Postulaciones.Application.Consolidacion.Comandos.ConfirmarRankingConvocatoria;
using Ascenso.Postulaciones.Application.Consolidacion.Comandos.ResolverCasoLimiteRanking;
using Ascenso.Postulaciones.Application.Consolidacion.DTOs;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Application.ListaEspera.Comandos.PromoverCandidatoListaEspera;
using Ascenso.Postulaciones.Application.ListaEspera.Comandos.RegistrarVacanteLiberada;
using Ascenso.Postulaciones.Application.ListaEspera.Consultas.ObtenerListaEsperaConvocatoria;
using Ascenso.Postulaciones.Application.ListaEspera.Consultas.ObtenerSiguienteCandidatoListaEspera;
using Ascenso.Postulaciones.Application.ListaEspera.DTOs;
using Ascenso.Postulaciones.Application.ListaEspera.Servicios;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Consolidacion.Agregados;
using Ascenso.Postulaciones.Domain.Consolidacion.ObjetosValor;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Evaluaciones.ObjetosValor;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.ListaEspera.Agregados;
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

// RF-10 (HU 10.2): Persistencia real en PostgreSQL (Testcontainers) de lista de espera — EntradaListaEsperaRepository, generación atómica, flujo E2E con adjudicable HTTP, índices/CHECK y concurrencia atómica C6.
[Collection(ColeccionPostgreSql.Nombre)]
public sealed class ListaEsperaPostgreSqlTests
{
    private static readonly DateTimeOffset _fechaBaseUtc = new(2026, 11, 27, 9, 0, 0, TimeSpan.Zero);

    private readonly PostgreSqlFixture _fixture;

    public ListaEsperaPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    // HU 10.2 (RF-10): EntradaListaEsperaRepository persiste rangos, omite colección vacía y consulta con AsNoTracking respetando orden FIFO y filtro por estado.
    [Fact]
    public async Task EntradaListaEsperaRepository_OperacionesCrudYFiltro_EjecutaConsultasAsNoTrackingOrdenadasEnPostgreSql()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var programaId = UuidV7.Nuevo();
        var actorId = UuidV7.Nuevo();
        var p1 = UuidV7.Nuevo();
        var p2 = UuidV7.Nuevo();
        var p3 = UuidV7.Nuevo();

        var e1 = EntradaListaEspera.Crear(convocatoriaId, programaId, p1, 1, 1500.00m, _fechaBaseUtc, actorId);
        e1.Promover(_fechaBaseUtc.AddMinutes(10), actorId, "Promovida primero");
        var e2 = EntradaListaEspera.Crear(convocatoriaId, programaId, p2, 2, 1400.00m, _fechaBaseUtc, actorId);
        e2.MarcarElegiblePorVacante(_fechaBaseUtc.AddMinutes(20), actorId);
        var e3 = EntradaListaEspera.Crear(convocatoriaId, programaId, p3, 3, 1300.00m, _fechaBaseUtc, actorId);

        await using (var contextoSemilla = _fixture.CrearContexto())
        {
            var repoSemilla = new EntradaListaEsperaRepository(contextoSemilla);
            await repoSemilla.AgregarRangoAsync([]);
            contextoSemilla.ChangeTracker.Entries<EntradaListaEspera>().Should().BeEmpty();

            await repoSemilla.AgregarRangoAsync([e3, e1, e2]);
            await contextoSemilla.GuardarCambiosAsync();
        }

        // Act
        await using var contextoLectura = _fixture.CrearContexto();
        var repo = new EntradaListaEsperaRepository(contextoLectura);

        var porId = await repo.ObtenerPorIdAsync(e2.Id);
        var porPostulacion = await repo.ObtenerPorPostulacionAsync(p3);
        var todasOrdenadas = await repo.ListarPorConvocatoriaAsync(convocatoriaId);
        var soloElegibles = await repo.ListarPorConvocatoriaAsync(convocatoriaId, EstadoListaEspera.ElegiblePorVacante);
        var siguientePendiente = await repo.ObtenerSiguientePendientePorConvocatoriaAsync(convocatoriaId);

        // Assert
        porId.Should().NotBeNull();
        porId!.PostulacionId.Should().Be(p2);
        porPostulacion.Should().NotBeNull();
        porPostulacion!.Id.Should().Be(e3.Id);
        todasOrdenadas.Select(e => e.PosicionOrden).Should().Equal(1, 2, 3);
        soloElegibles.Should().ContainSingle().Which.Id.Should().Be(e2.Id);
        siguientePendiente.Should().NotBeNull();
        siguientePendiente!.Id.Should().Be(e2.Id);
        contextoLectura.ChangeTracker.Entries().Should().BeEmpty();
    }

    // HU 10.2 (RF-10): EntradaListaEsperaRepository y GestorConcurrenciaListaEsperaPostgreSql validan guardas (incluido elemento nulo en AgregarRangoAsync) y se registran Scoped en DI.
    [Fact]
    public async Task RepositorioYGestorListaEspera_ConArgumentosInvalidosYRegistroDi_ValidanGuardasYResuelvenScoped()
    {
        // Arrange
        var ctorRepoNulo = () => new EntradaListaEsperaRepository(null!);
        var ctorGestorNulo = () => new GestorConcurrenciaListaEsperaPostgreSql(null!);
        await using var contexto = _fixture.CrearContexto();
        var repo = new EntradaListaEsperaRepository(contexto);
        var gestor = new GestorConcurrenciaListaEsperaPostgreSql(contexto);
        var entradaValida = EntradaListaEspera.Crear(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            1,
            1500.00m,
            _fechaBaseUtc,
            UuidV7.Nuevo());

        var servicios = new ServiceCollection();
        servicios.AgregarInfraestructuraPostulaciones(PostulacionesDbContextFactory.CadenaConexionPorDefecto);

        // Act
        using var proveedor = servicios.BuildServiceProvider();
        using var scope = proveedor.CreateScope();

        // Assert
        ctorRepoNulo.Should().Throw<ArgumentNullException>();
        ctorGestorNulo.Should().Throw<ArgumentNullException>();
        await FluentActions.Awaiting(() => repo.AgregarRangoAsync(null!)).Should().ThrowAsync<ArgumentNullException>();
        await FluentActions.Awaiting(() => repo.AgregarRangoAsync([entradaValida, null!])).Should().ThrowAsync<ArgumentException>();
        await FluentActions.Awaiting(() => repo.ObtenerPorIdAsync(Guid.Empty)).Should().ThrowAsync<ArgumentException>();
        await FluentActions.Awaiting(() => repo.ObtenerPorPostulacionAsync(Guid.Empty)).Should().ThrowAsync<ArgumentException>();
        await FluentActions.Awaiting(() => repo.ListarPorConvocatoriaAsync(Guid.Empty)).Should().ThrowAsync<ArgumentException>();
        await FluentActions.Awaiting(() => repo.ListarPorConvocatoriaAsync(UuidV7.Nuevo(), (EstadoListaEspera)999)).Should().ThrowAsync<ArgumentOutOfRangeException>();
        await FluentActions.Awaiting(() => repo.ObtenerSiguientePendientePorConvocatoriaAsync(Guid.Empty)).Should().ThrowAsync<ArgumentException>();
        await FluentActions.Awaiting(() => gestor.EjecutarConBloqueoConvocatoriaAsync(Guid.Empty, (_, _) => Task.FromResult(1)))
            .Should().ThrowAsync<ArgumentException>();
        await FluentActions.Awaiting(() => gestor.EjecutarConBloqueoConvocatoriaAsync<int>(UuidV7.Nuevo(), null!))
            .Should().ThrowAsync<ArgumentNullException>();

        servicios.Should().Contain(d =>
            d.ServiceType == typeof(IEntradaListaEsperaRepository)
            && d.ImplementationType == typeof(EntradaListaEsperaRepository)
            && d.Lifetime == ServiceLifetime.Scoped);
        servicios.Should().Contain(d =>
            d.ServiceType == typeof(IGestorConcurrenciaListaEspera)
            && d.ImplementationType == typeof(GestorConcurrenciaListaEsperaPostgreSql)
            && d.Lifetime == ServiceLifetime.Scoped);
        scope.ServiceProvider.GetRequiredService<IEntradaListaEsperaRepository>().Should().BeOfType<EntradaListaEsperaRepository>();
        scope.ServiceProvider.GetRequiredService<IGestorConcurrenciaListaEspera>().Should().BeOfType<GestorConcurrenciaListaEsperaPostgreSql>();
    }

    // HU 10.2 (RF-10 / HU 10.1): Confirmar ranking genera atómicamente EntradaListaEspera preservando orden de HU 10.1 y cero filas cuando no hay fuera de cupo.
    [Fact]
    public async Task ConfirmarRanking_ConCasoLimiteYSinFueraDeCupo_GeneraListaEsperaAtomicaConOrdenEsperado()
    {
        // Arrange — Escenario 1: Caso límite presupuestario (p1 y p3 dentro de cupo; p2 y p4 a lista de espera)
        var coordinadorId = UuidV7.Nuevo();
        var convocatoriaId = UuidV7.Nuevo();
        var programaId = UuidV7.Nuevo();
        var p1 = UuidV7.Nuevo();
        var p2 = UuidV7.Nuevo();
        var p3 = UuidV7.Nuevo();
        var p4 = UuidV7.Nuevo();

        await using (var contextoSemilla = _fixture.CrearContexto())
        {
            contextoSemilla.ResultadosConsolidadosRanking.AddRange(
                CrearResultadoProvisional(convocatoriaId, p1, 95.00m, _fechaBaseUtc.AddMinutes(1), coordinadorId),
                CrearResultadoProvisional(convocatoriaId, p2, 88.00m, _fechaBaseUtc.AddMinutes(2), coordinadorId),
                CrearResultadoProvisional(convocatoriaId, p3, 82.00m, _fechaBaseUtc.AddMinutes(3), coordinadorId),
                CrearResultadoProvisional(convocatoriaId, p4, 75.00m, _fechaBaseUtc.AddMinutes(4), coordinadorId));
            await contextoSemilla.GuardarCambiosAsync();
        }

        var disponibilidad = CrearStubDisponibilidad(convocatoriaId, programaId, cupos: 3, presupuestoEfectivo: 2600.00m);
        var montos = CrearStubMontos(convocatoriaId, programaId, new Dictionary<Guid, decimal>
        {
            [p1] = 1500.00m,
            [p2] = 1800.00m,
            [p3] = 1000.00m,
            [p4] = 900.00m
        });

        await using (var contextoResolver = _fixture.CrearContexto())
        {
            var relojResolver = new FakeTimeProvider(_fechaBaseUtc.AddMinutes(20));
            var resolverHandler = new ResolverCasoLimiteRankingCommandHandler(
                new UsuarioActualFijo(coordinadorId),
                new PermisosUsuarioFijo(ResolverCasoLimiteRankingCommandHandler.PermisoEvaluacionesConsolidar),
                new ConsultaJefaturaComiteRepository(contextoResolver),
                new VerificadorConflictoInteresDecisor(contextoResolver),
                new RankingConvocatoriaRepository(contextoResolver),
                new ConsultaEstadoEvaluacionesConvocatoriaRepository(contextoResolver),
                new ConvocatoriaEvaluacionCerradaFija(relojResolver),
                disponibilidad,
                montos,
                contextoResolver,
                new ResolverCasoLimiteRankingCommandValidator(),
                relojResolver);

            await resolverHandler.HandleAsync(new ResolverCasoLimiteRankingCommand(
                convocatoriaId,
                [p3],
                "Se selecciona p3 por ajustarse al presupuesto remanente de 1100.00 USD."));
        }

        // Act — 1. Confirmar ranking con lista de espera
        var fechaConfirmacion = _fechaBaseUtc.AddHours(1);
        await using (var contextoConfirmar = _fixture.CrearContexto())
        {
            var confirmarHandler = CrearConfirmarHandlerReal(
                contextoConfirmar,
                coordinadorId,
                fechaConfirmacion,
                disponibilidad,
                montos);

            var rankingConfirmado = await confirmarHandler.HandleAsync(new ConfirmarRankingConvocatoriaCommand(convocatoriaId));
            rankingConfirmado.EstadoRanking.Should().Be("CONFIRMADO");
        }

        // Assert — 1. Verificar entradas generadas con orden FIFO 1 (p2) y 2 (p4)
        await using (var contextoVerificar = _fixture.CrearContexto())
        {
            var entradas = await new EntradaListaEsperaRepository(contextoVerificar)
                .ListarPorConvocatoriaAsync(convocatoriaId);

            entradas.Should().HaveCount(2);
            entradas[0].PostulacionId.Should().Be(p2);
            entradas[0].ProgramaBecaId.Should().Be(programaId);
            entradas[0].PosicionOrden.Should().Be(1);
            entradas[0].MontoEstimadoBecaSnapshot.Should().Be(1800.00m);
            entradas[0].Estado.Should().Be(EstadoListaEspera.EnEspera);
            entradas[0].FechaIngreso.Should().Be(fechaConfirmacion);
            entradas[0].FechaElegibilidad.Should().BeNull();
            entradas[0].FechaPromocion.Should().BeNull();
            entradas[0].PromovidoPorUsuarioId.Should().BeNull();
            entradas[0].MotivoPromocion.Should().BeNull();
            entradas[0].Version.Should().Be(1);

            entradas[1].PostulacionId.Should().Be(p4);
            entradas[1].PosicionOrden.Should().Be(2);
            entradas[1].MontoEstimadoBecaSnapshot.Should().Be(900.00m);
            entradas[1].Estado.Should().Be(EstadoListaEspera.EnEspera);
        }

        // Arrange & Act — Escenario 2: 100% dentro de cupo genera cero filas en entradas_lista_espera
        var convocatoriaSinEsperaId = UuidV7.Nuevo();
        var q1 = UuidV7.Nuevo();
        var q2 = UuidV7.Nuevo();

        await using (var contextoSemilla2 = _fixture.CrearContexto())
        {
            contextoSemilla2.ResultadosConsolidadosRanking.AddRange(
                CrearResultadoProvisional(convocatoriaSinEsperaId, q1, 94.00m, _fechaBaseUtc.AddMinutes(1), coordinadorId),
                CrearResultadoProvisional(convocatoriaSinEsperaId, q2, 91.00m, _fechaBaseUtc.AddMinutes(2), coordinadorId));
            await contextoSemilla2.GuardarCambiosAsync();
        }

        var dispSinEspera = CrearStubDisponibilidad(convocatoriaSinEsperaId, programaId, cupos: 5, presupuestoEfectivo: 10000.00m);
        var montosSinEspera = CrearStubMontos(convocatoriaSinEsperaId, programaId, new Dictionary<Guid, decimal>
        {
            [q1] = 1500.00m,
            [q2] = 1500.00m
        });

        await using (var contextoConfirmar2 = _fixture.CrearContexto())
        {
            var confirmarHandler2 = CrearConfirmarHandlerReal(
                contextoConfirmar2,
                coordinadorId,
                fechaConfirmacion.AddMinutes(5),
                dispSinEspera,
                montosSinEspera);

            var ranking2 = await confirmarHandler2.HandleAsync(new ConfirmarRankingConvocatoriaCommand(convocatoriaSinEsperaId));
            ranking2.EstadoRanking.Should().Be("CONFIRMADO");
        }

        // Assert — 2. Sin filas en lista de espera
        await using var contextoVerificar2 = _fixture.CrearContexto();
        var entradasVacias = await new EntradaListaEsperaRepository(contextoVerificar2)
            .ListarPorConvocatoriaAsync(convocatoriaSinEsperaId);
        entradasVacias.Should().BeEmpty();
    }

    // HU 10.2 (RF-10): Flujo E2E en PostgreSQL real — vacante liberada, validaciones FIFO/cupo/presupuesto, promoción manual y contrato HTTP real /adjudicable vía PostulacionesWebApplicationFactory.
    [Fact]
    public async Task FlujoCompletoListaEspera_EnPostgreSqlYHttpAdjudicableReal_TransicionaYActualizaAdjudicabilidad()
    {
        // Arrange
        var fechaInicio = _fechaBaseUtc.AddHours(1);
        var convocatoriaId = UuidV7.Nuevo();
        var programaId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var p1 = UuidV7.Nuevo();
        var p2 = UuidV7.Nuevo();
        var p3 = UuidV7.Nuevo();

        await using (var contextoSemilla = _fixture.CrearContexto())
        {
            contextoSemilla.ResultadosConsolidadosRanking.AddRange(
                CrearResultadoProvisional(convocatoriaId, p1, 95.00m, fechaInicio.AddMinutes(1), coordinadorId),
                CrearResultadoProvisional(convocatoriaId, p2, 86.00m, fechaInicio.AddMinutes(2), coordinadorId),
                CrearResultadoProvisional(convocatoriaId, p3, 80.00m, fechaInicio.AddMinutes(3), coordinadorId));
            await contextoSemilla.GuardarCambiosAsync();
        }

        var dispConfirmar = CrearStubDisponibilidad(convocatoriaId, programaId, cupos: 1, presupuestoEfectivo: 5000.00m);
        var montos = CrearStubMontos(convocatoriaId, programaId, new Dictionary<Guid, decimal>
        {
            [p1] = 1500.00m,
            [p2] = 1500.00m,
            [p3] = 1200.00m
        });

        await using (var contextoConfirmar = _fixture.CrearContexto())
        {
            var confirmar = CrearConfirmarHandlerReal(contextoConfirmar, coordinadorId, fechaInicio.AddMinutes(10), dispConfirmar, montos);
            await confirmar.HandleAsync(new ConfirmarRankingConvocatoriaCommand(convocatoriaId));
        }

        // Act — 1. Registrar vacante liberada -> p2 pasa a ELEGIBLE_POR_VACANTE sin promover
        var fechaVacante = fechaInicio.AddMinutes(20);
        EntradaListaEsperaDto entradaElegibleDto;
        await using (var contextoVacante = _fixture.CrearContexto())
        {
            var vacanteHandler = new RegistrarVacanteLiberadaCommandHandler(
                new UsuarioActualFijo(coordinadorId),
                new GestorConcurrenciaListaEsperaPostgreSql(contextoVacante),
                contextoVacante,
                new RegistrarVacanteLiberadaCommandValidator(),
                new FakeTimeProvider(fechaVacante));

            entradaElegibleDto = await vacanteHandler.HandleAsync(
                new RegistrarVacanteLiberadaCommand(convocatoriaId, "Rechazo de oferta inicial."));
        }

        entradaElegibleDto.PostulacionId.Should().Be(p2);
        entradaElegibleDto.PosicionOrden.Should().Be(1);
        entradaElegibleDto.Estado.Should().Be("ELEGIBLE_POR_VACANTE");
        entradaElegibleDto.FechaElegibilidad.Should().Be(fechaVacante);
        entradaElegibleDto.FechaPromocion.Should().BeNull();
        entradaElegibleDto.Version.Should().Be(2);

        // Act & Assert — 2. /adjudicable HTTP real sobre PostulacionesWebApplicationFactory retorna false mientras es ELEGIBLE_POR_VACANTE
        using var fabricaApi = PostulacionesWebApplicationFactory.Crear(
            cadenaConexionPostgreSql: _fixture.CadenaConexion,
            reloj: new FakeTimeProvider(fechaVacante));
        using var clienteHttp = PostulacionesWebApplicationFactory.CrearClienteTokenServicio(
            fabricaApi,
            scopes: [PoliticasAutorizacionConsolidacion.ScopeLecturaInterna]);

        var respAntes = await clienteHttp.GetAsync($"/internal/v1/postulaciones/{p2}/adjudicable");
        respAntes.StatusCode.Should().Be(HttpStatusCode.OK);
        var adjAntes = await respAntes.Content.ReadFromJsonAsync<AdjudicabilidadPostulacionDto>();
        adjAntes!.Adjudicable.Should().BeFalse();
        adjAntes.PromovidaDeListaEspera.Should().BeFalse();
        adjAntes.EstadoListaEspera.Should().Be("ELEGIBLE_POR_VACANTE");
        adjAntes.MotivoNoAdjudicable.Should().Be("FUERA_DE_CUPO_EN_LISTA_DE_ESPERA");

        Guid entrada2Id;
        await using (var contextoConsulta = _fixture.CrearContexto())
        {
            var lista = await new EntradaListaEsperaRepository(contextoConsulta).ListarPorConvocatoriaAsync(convocatoriaId);
            entrada2Id = lista.Single(e => e.PostulacionId == p3).Id;
        }

        // Act & Assert — 3. Rechazos FIFO (409), sin cupo (409) y presupuesto insuficiente (422)
        var dispValida = CrearStubDisponibilidad(convocatoriaId, programaId, cupos: 1, presupuestoEfectivo: 2000.00m);
        await using (var contextoFifo = _fixture.CrearContexto())
        {
            var promoverFifo = CrearPromoverHandlerReal(contextoFifo, coordinadorId, fechaInicio.AddMinutes(30), dispValida);
            var exFifo = (await FluentActions.Awaiting(() => promoverFifo.HandleAsync(new PromoverCandidatoListaEsperaCommand(convocatoriaId, entrada2Id)))
                .Should().ThrowAsync<OrdenListaEsperaVioladoException>()).Which;
            exFifo.Codigo.Should().Be(OrdenListaEsperaVioladoException.CodigoError);
            exFifo.EstadoHttp.Should().Be(409);
        }

        var dispSinCupo = CrearStubDisponibilidad(convocatoriaId, programaId, cupos: 0, presupuestoEfectivo: 2000.00m);
        await using (var contextoSinCupo = _fixture.CrearContexto())
        {
            var promoverSinCupo = CrearPromoverHandlerReal(contextoSinCupo, coordinadorId, fechaInicio.AddMinutes(31), dispSinCupo);
            var exSinCupo = (await FluentActions.Awaiting(() => promoverSinCupo.HandleAsync(new PromoverCandidatoListaEsperaCommand(convocatoriaId, entradaElegibleDto.Id)))
                .Should().ThrowAsync<SinCupoDisponiblePromocionException>()).Which;
            exSinCupo.Codigo.Should().Be(SinCupoDisponiblePromocionException.CodigoError);
            exSinCupo.EstadoHttp.Should().Be(409);
        }

        var dispSinPresupuesto = CrearStubDisponibilidad(convocatoriaId, programaId, cupos: 1, presupuestoEfectivo: 1000.00m);
        await using (var contextoSinPresupuesto = _fixture.CrearContexto())
        {
            var promoverSinPresupuesto = CrearPromoverHandlerReal(contextoSinPresupuesto, coordinadorId, fechaInicio.AddMinutes(32), dispSinPresupuesto);
            var exSinPresupuesto = (await FluentActions.Awaiting(() => promoverSinPresupuesto.HandleAsync(new PromoverCandidatoListaEsperaCommand(convocatoriaId, entradaElegibleDto.Id)))
                .Should().ThrowAsync<PresupuestoInsuficientePromocionException>()).Which;
            exSinPresupuesto.Codigo.Should().Be(PresupuestoInsuficientePromocionException.CodigoError);
            exSinPresupuesto.EstadoHttp.Should().Be(422);
        }

        // Act — 4. Promoción manual asistida exitosa -> PROMOVIDA
        var fechaPromocion = fechaInicio.AddMinutes(40);
        PromocionListaEsperaDto promocionDto;
        await using (var contextoPromover = _fixture.CrearContexto())
        {
            var promoverHandler = CrearPromoverHandlerReal(contextoPromover, coordinadorId, fechaPromocion, dispValida);
            promocionDto = await promoverHandler.HandleAsync(new PromoverCandidatoListaEsperaCommand(
                convocatoriaId,
                entradaElegibleDto.Id,
                "Promoción confirmada tras validar disponibilidad real en MS-PRG."));
        }

        // Assert — 4. Estado promovido, /adjudicable HTTP = true y consultas CQRS reales
        promocionDto.HabilitadaParaAdjudicacion.Should().BeTrue();
        promocionDto.Entrada.Estado.Should().Be("PROMOVIDA");
        promocionDto.Entrada.PromovidoPorUsuarioId.Should().Be(coordinadorId);
        promocionDto.Entrada.FechaPromocion.Should().Be(fechaPromocion);
        promocionDto.Entrada.FechaElegibilidad.Should().Be(fechaVacante);
        promocionDto.Entrada.Version.Should().Be(3);

        var respDespues = await clienteHttp.GetAsync($"/internal/v1/postulaciones/{p2}/adjudicable");
        respDespues.StatusCode.Should().Be(HttpStatusCode.OK);
        var adjDespues = await respDespues.Content.ReadFromJsonAsync<AdjudicabilidadPostulacionDto>();
        adjDespues!.PostulacionId.Should().Be(p2);
        adjDespues.Adjudicable.Should().BeTrue();
        adjDespues.MotivoNoAdjudicable.Should().BeNull();
        adjDespues.PromovidaDeListaEspera.Should().BeTrue();
        adjDespues.EstadoListaEspera.Should().Be("PROMOVIDA");
        adjDespues.PosicionListaEspera.Should().Be(1);
        adjDespues.FechaPromocionListaEspera.Should().Be(fechaPromocion);
        adjDespues.ProgramaBecaId.Should().Be(programaId);

        await using var contextoLectura = _fixture.CrearContexto();
        var repoLista = new EntradaListaEsperaRepository(contextoLectura);
        var listaDto = await new ObtenerListaEsperaConvocatoriaQueryHandler(
            repoLista,
            new ObtenerListaEsperaConvocatoriaQueryValidator())
            .HandleAsync(new ObtenerListaEsperaConvocatoriaQuery(convocatoriaId));
        var siguienteDto = await new ObtenerSiguienteCandidatoListaEsperaQueryHandler(
            repoLista,
            new ObtenerSiguienteCandidatoListaEsperaQueryValidator())
            .HandleAsync(new ObtenerSiguienteCandidatoListaEsperaQuery(convocatoriaId));

        listaDto.TotalEnListaEspera.Should().Be(2);
        listaDto.TotalPromovidas.Should().Be(1);
        listaDto.TotalEnEspera.Should().Be(1);
        listaDto.TotalElegiblesPorVacante.Should().Be(0);
        siguienteDto.PostulacionId.Should().Be(p3);
        siguienteDto.PosicionOrden.Should().Be(2);
    }

    // HU 10.2 (RF-10): Los índices únicos de entradas_lista_espera rechazan postulación duplicada (EntradaListaEsperaDuplicadaException) y posición duplicada (409 RESTRICCION_UNICIDAD).
    [Fact]
    public async Task IndicesUnicosListaEspera_AlDuplicarPostulacionOPosicion_LanzanExcepcionesDeConflicto409()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var programaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var actorId = UuidV7.Nuevo();

        await using (var ctxSemilla = _fixture.CrearContexto())
        {
            ctxSemilla.EntradasListaEspera.Add(
                EntradaListaEspera.Crear(convocatoriaId, programaId, postulacionId, 1, 1500.00m, _fechaBaseUtc, actorId));
            await ctxSemilla.GuardarCambiosAsync();
        }

        // Act & Assert — 1. Postulación duplicada -> EntradaListaEsperaDuplicadaException (409)
        await using (var ctxDupPost = _fixture.CrearContexto())
        {
            ctxDupPost.EntradasListaEspera.Add(
                EntradaListaEspera.Crear(convocatoriaId, programaId, postulacionId, 2, 1500.00m, _fechaBaseUtc, actorId));

            var exDupPost = (await FluentActions.Awaiting(() => ctxDupPost.GuardarCambiosAsync())
                .Should().ThrowAsync<EntradaListaEsperaDuplicadaException>()).Which;
            exDupPost.Codigo.Should().Be(EntradaListaEsperaDuplicadaException.CodigoError);
            exDupPost.EstadoHttp.Should().Be(409);
        }

        // Act & Assert — 2. Posición duplicada en misma convocatoria -> ExcepcionConflictoConcurrencia (409 RESTRICCION_UNICIDAD)
        await using var ctxDupPos = _fixture.CrearContexto();
        ctxDupPos.EntradasListaEspera.Add(
            EntradaListaEspera.Crear(convocatoriaId, programaId, UuidV7.Nuevo(), 1, 1500.00m, _fechaBaseUtc, actorId));

        var exDupPos = (await FluentActions.Awaiting(() => ctxDupPos.GuardarCambiosAsync())
            .Should().ThrowAsync<ExcepcionConflictoConcurrencia>()).Which;
        exDupPos.Codigo.Should().Be(ExcepcionConflictoConcurrencia.CodigoRestriccionUnicidad);
        exDupPos.EstadoHttp.Should().Be(409);
    }

    // HU 10.2 (RF-10): Las 4 restricciones CHECK de entradas_lista_espera en PostgreSQL rechazan estados, coherencias, posiciones y montos inválidos.
    [Theory]
    [MemberData(nameof(CasosViolacionCheckListaEspera))]
    public async Task InsertarFilaDirecta_CuandoViolaCheckDeListaEspera_RechazaConCheckViolationEsperada(
        int posicionOrden,
        decimal monto,
        string estado,
        bool conFechaElegibilidad,
        bool conFechaPromocion,
        bool conPromovidoPor,
        string checkEsperada)
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var programaId = UuidV7.Nuevo();
        var actorId = UuidV7.Nuevo();
        DateTimeOffset? fechaElegibilidad = conFechaElegibilidad ? _fechaBaseUtc : null;
        DateTimeOffset? fechaPromocion = conFechaPromocion ? _fechaBaseUtc : null;
        Guid? promovidoPor = conPromovidoPor ? actorId : null;
        await using var contexto = _fixture.CrearContexto();

        // Act
        var accion = () => contexto.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO postulaciones.entradas_lista_espera (
                id, convocatoria_id, programa_beca_id, postulacion_id, posicion_orden,
                monto_estimado_beca_snapshot, estado, fecha_ingreso, fecha_elegibilidad,
                fecha_promocion, promovido_por_usuario_id, motivo_promocion,
                fecha_creacion, usuario_creacion_id, fecha_ultima_modificacion,
                usuario_modificacion_id, version)
            VALUES (
                {UuidV7.Nuevo()}, {convocatoriaId}, {programaId}, {UuidV7.Nuevo()}, {posicionOrden},
                {monto}, {estado}, {_fechaBaseUtc}, {fechaElegibilidad},
                {fechaPromocion}, {promovidoPor}, {(string?)null},
                {_fechaBaseUtc}, {actorId}, {_fechaBaseUtc},
                {actorId}, 1)
            """);

        // Assert
        var pg = (await accion.Should().ThrowAsync<PostgresException>()).Which;
        pg.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
        pg.ConstraintName.Should().Be(checkEsperada);
    }

    // HU 10.2 (RF-10 / C6): Dos coordinadores promoviendo al mismo candidato en paralelo se serializan con pg_advisory_xact_lock + FOR UPDATE sin doble promoción.
    [Fact]
    public async Task ConcurrenciaPromocionC6_ConDosCoordinadoresSimultaneos_PromueveUnoYRechazaSegundoCon409()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var programaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var coordinadorA = UuidV7.Nuevo();
        var coordinadorB = UuidV7.Nuevo();
        var fecha = _fechaBaseUtc.AddHours(5);

        var resultado = CrearResultadoProvisional(convocatoriaId, postulacionId, 86.00m, fecha.AddMinutes(-10), coordinadorA);
        resultado.ConfirmarRanking(2, 1500.00m, ClasificacionRanking.ListaDeEspera, fecha.AddMinutes(-5), coordinadorA);

        var entrada = EntradaListaEspera.Crear(convocatoriaId, programaId, postulacionId, 1, 1500.00m, fecha.AddMinutes(-5), coordinadorA);
        entrada.MarcarElegiblePorVacante(fecha.AddMinutes(-1), coordinadorA);

        await using (var ctxSemilla = _fixture.CrearContexto())
        {
            ctxSemilla.ResultadosConsolidadosRanking.Add(resultado);
            ctxSemilla.EntradasListaEspera.Add(entrada);
            await ctxSemilla.GuardarCambiosAsync();
        }

        var primeroDentroDelLock = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var liberarPrimero = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var disponibilidadA = Substitute.For<IDisponibilidadRankingClient>();
        disponibilidadA.ObtenerDisponibilidadPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(async _ =>
            {
                primeroDentroDelLock.TrySetResult();
                await liberarPrimero.Task;
                return (DisponibilidadProgramaRanking?)new DisponibilidadProgramaRanking(
                    convocatoriaId,
                    programaId,
                    cuposAsignadosConvocatoria: 3,
                    cuposDisponiblesPrograma: 1,
                    presupuestoDisponibleBruto: 5000.00m,
                    presupuestoComprometidoRenovaciones: 0.00m,
                    moneda: "USD");
            });

        var disponibilidadB = CrearStubDisponibilidad(convocatoriaId, programaId, cupos: 1, presupuestoEfectivo: 5000.00m);

        // Act
        var tareaA = Task.Run(() => IntentarPromoverConcurrenteAsync(
            convocatoriaId,
            entrada.Id,
            coordinadorA,
            fecha.AddMinutes(1),
            "Promovido por A",
            disponibilidadA));

        await primeroDentroDelLock.Task;

        var tareaB = Task.Run(() => IntentarPromoverConcurrenteAsync(
            convocatoriaId,
            entrada.Id,
            coordinadorB,
            fecha.AddMinutes(2),
            "Promovido por B",
            disponibilidadB));

        await Task.Delay(150);
        tareaB.IsCompleted.Should().BeFalse("la segunda transacción debe esperar el bloqueo C6 de la convocatoria");

        liberarPrimero.TrySetResult();
        var resultados = await Task.WhenAll(tareaA, tareaB);

        // Assert
        resultados[0].Promovido.Should().BeTrue();
        resultados[0].YaPromovida409.Should().BeFalse();
        resultados[1].Promovido.Should().BeFalse();
        resultados[1].YaPromovida409.Should().BeTrue();

        await using var ctxVerificar = _fixture.CrearContexto();
        var persistida = await new EntradaListaEsperaRepository(ctxVerificar).ObtenerPorIdAsync(entrada.Id);
        persistida.Should().NotBeNull();
        persistida!.Estado.Should().Be(EstadoListaEspera.Promovida);
        persistida.PromovidoPorUsuarioId.Should().Be(coordinadorA);
        persistida.FechaPromocion.Should().Be(fecha.AddMinutes(1));
        persistida.MotivoPromocion.Should().Be("Promovido por A");
        persistida.Version.Should().Be(3);
    }

    // HU 10.2 (RF-10 / C6): Dos registros paralelos de vacante liberada con Task.WhenAll se serializan marcando posición 1 y posición 2 sin colisión.
    [Fact]
    public async Task ConcurrenciaVacantesLiberadasC6_ConDosSolicitudesParalelas_MarcaPosicion1YPosicion2SinColision()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var programaId = UuidV7.Nuevo();
        var actorId = UuidV7.Nuevo();
        var fecha = _fechaBaseUtc.AddHours(6);

        var e1 = EntradaListaEspera.Crear(convocatoriaId, programaId, UuidV7.Nuevo(), 1, 1500.00m, fecha, actorId);
        var e2 = EntradaListaEspera.Crear(convocatoriaId, programaId, UuidV7.Nuevo(), 2, 1400.00m, fecha, actorId);
        var e3 = EntradaListaEspera.Crear(convocatoriaId, programaId, UuidV7.Nuevo(), 3, 1300.00m, fecha, actorId);

        await using (var ctxSemilla = _fixture.CrearContexto())
        {
            ctxSemilla.EntradasListaEspera.AddRange(e1, e2, e3);
            await ctxSemilla.GuardarCambiosAsync();
        }

        var disparo = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        // Act
        var tarea1 = Task.Run(() => EjecutarVacanteConcurrenteAsync(convocatoriaId, actorId, fecha.AddMinutes(5), disparo.Task));
        var tarea2 = Task.Run(() => EjecutarVacanteConcurrenteAsync(convocatoriaId, actorId, fecha.AddMinutes(6), disparo.Task));

        disparo.TrySetResult();
        var resultados = await Task.WhenAll(tarea1, tarea2);

        // Assert
        resultados.Select(r => r.PosicionOrden).Should().BeEquivalentTo([1, 2]);
        resultados.Should().OnlyContain(r => r.Estado == "ELEGIBLE_POR_VACANTE" && r.Version == 2);

        await using var ctxVerificar = _fixture.CrearContexto();
        var persistidas = await new EntradaListaEsperaRepository(ctxVerificar).ListarPorConvocatoriaAsync(convocatoriaId);
        persistidas.Should().HaveCount(3);
        persistidas[0].PosicionOrden.Should().Be(1);
        persistidas[0].Estado.Should().Be(EstadoListaEspera.ElegiblePorVacante);
        persistidas[0].Version.Should().Be(2);
        persistidas[1].PosicionOrden.Should().Be(2);
        persistidas[1].Estado.Should().Be(EstadoListaEspera.ElegiblePorVacante);
        persistidas[1].Version.Should().Be(2);
        persistidas[2].PosicionOrden.Should().Be(3);
        persistidas[2].Estado.Should().Be(EstadoListaEspera.EnEspera);
        persistidas[2].Version.Should().Be(1);
    }

    public static TheoryData<int, decimal, string, bool, bool, bool, string>
        CasosViolacionCheckListaEspera() => new()
    {
        { 10, 1500.00m, "ESTADO_INVALIDO", false, false, false, "ck_entradas_lista_espera_estado_valido" },
        { 11, 1500.00m, "EN_ESPERA", true, false, false, "ck_entradas_lista_espera_estado_coherente" },
        { 12, 1500.00m, "ELEGIBLE_POR_VACANTE", false, false, false, "ck_entradas_lista_espera_estado_coherente" },
        { 13, 1500.00m, "PROMOVIDA", false, true, false, "ck_entradas_lista_espera_estado_coherente" },
        { 0, 1500.00m, "EN_ESPERA", false, false, false, "ck_entradas_lista_espera_posicion_positiva" },
        { 14, 0.00m, "EN_ESPERA", false, false, false, "ck_entradas_lista_espera_monto_positivo" }
    };

    private async Task<(bool Promovido, bool YaPromovida409)> IntentarPromoverConcurrenteAsync(
        Guid convocatoriaId,
        Guid entradaId,
        Guid coordinadorId,
        DateTimeOffset instantePromocion,
        string motivo,
        IDisponibilidadRankingClient disponibilidadClient)
    {
        await using var contexto = _fixture.CrearContexto();
        var handler = CrearPromoverHandlerReal(contexto, coordinadorId, instantePromocion, disponibilidadClient);

        try
        {
            await handler.HandleAsync(new PromoverCandidatoListaEsperaCommand(convocatoriaId, entradaId, motivo));
            return (true, false);
        }
        catch (EntradaListaEsperaYaPromovidaException ex) when (ex.EstadoHttp == 409 && ex.Codigo == EntradaListaEsperaYaPromovidaException.CodigoError)
        {
            return (false, true);
        }
    }

    private async Task<EntradaListaEsperaDto> EjecutarVacanteConcurrenteAsync(
        Guid convocatoriaId,
        Guid actorId,
        DateTimeOffset instante,
        Task disparo)
    {
        await disparo;
        await using var contexto = _fixture.CrearContexto();
        var handler = new RegistrarVacanteLiberadaCommandHandler(
            new UsuarioActualFijo(actorId),
            new GestorConcurrenciaListaEsperaPostgreSql(contexto),
            contexto,
            new RegistrarVacanteLiberadaCommandValidator(),
            new FakeTimeProvider(instante));

        return await handler.HandleAsync(new RegistrarVacanteLiberadaCommand(convocatoriaId, "Vacante paralela"));
    }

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

    private static ConfirmarRankingConvocatoriaCommandHandler CrearConfirmarHandlerReal(
        PostulacionesDbContext contexto,
        Guid coordinadorId,
        DateTimeOffset instanteConfirmacion,
        IDisponibilidadRankingClient disponibilidadClient,
        IProveedorMontoEstimadoBeca proveedorMonto)
    {
        var reloj = new FakeTimeProvider(instanteConfirmacion);
        var generadorReal = new GeneradorListaEsperaRankingAdapter(new EntradaListaEsperaRepository(contexto));

        return new ConfirmarRankingConvocatoriaCommandHandler(
            new UsuarioActualFijo(coordinadorId),
            new RankingConvocatoriaRepository(contexto),
            new ConsultaEstadoEvaluacionesConvocatoriaRepository(contexto),
            new ConvocatoriaEvaluacionCerradaFija(reloj),
            disponibilidadClient,
            proveedorMonto,
            generadorReal,
            contexto,
            new ConfirmarRankingConvocatoriaCommandValidator(),
            reloj);
    }

    private static PromoverCandidatoListaEsperaCommandHandler CrearPromoverHandlerReal(
        PostulacionesDbContext contexto,
        Guid coordinadorId,
        DateTimeOffset instantePromocion,
        IDisponibilidadRankingClient disponibilidadClient)
        => new(
            new UsuarioActualFijo(coordinadorId),
            new GestorConcurrenciaListaEsperaPostgreSql(contexto),
            new ResultadoConsolidadoRepository(contexto),
            disponibilidadClient,
            contexto,
            new PromoverCandidatoListaEsperaCommandValidator(),
            new FakeTimeProvider(instantePromocion));

    private static IDisponibilidadRankingClient CrearStubDisponibilidad(
        Guid convocatoriaId,
        Guid programaId,
        int cupos,
        decimal presupuestoEfectivo)
    {
        var client = Substitute.For<IDisponibilidadRankingClient>();
        client.ObtenerDisponibilidadPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(new DisponibilidadProgramaRanking(
                convocatoriaId,
                programaId,
                cuposAsignadosConvocatoria: cupos,
                cuposDisponiblesPrograma: cupos,
                presupuestoDisponibleBruto: presupuestoEfectivo,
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

    private sealed class PermisosUsuarioFijo(params string[] permisos) : IPermisosUsuarioActual
    {
        public bool TienePermiso(string permiso) => permisos.Contains(permiso, StringComparer.OrdinalIgnoreCase);
    }
}
