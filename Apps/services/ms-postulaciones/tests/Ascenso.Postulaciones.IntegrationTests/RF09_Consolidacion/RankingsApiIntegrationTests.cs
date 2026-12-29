using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Ascenso.Postulaciones.Api.Desarrollo;
using Ascenso.Postulaciones.Api.Seguridad;
using Ascenso.Postulaciones.Application.Consolidacion.DTOs;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Consolidacion.Agregados;
using Ascenso.Postulaciones.Domain.Consolidacion.ObjetosValor;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Evaluaciones.ObjetosValor;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.IntegrationTests.Compartido;
using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NSubstitute;

namespace Ascenso.Postulaciones.IntegrationTests.RF09_Consolidacion;

// RF-09 (HU 9.2 y HU 37.1): Integración HTTP de RankingsController y PostulacionesInternasController — corte provisional/confirmado, empates, discrepancias, adjudicabilidad, fail-closed 503 y matriz PBAC/Service Token.
public sealed class RankingsApiIntegrationTests : IClassFixture<PostulacionesWebApplicationFactory>
{
    private const string RolCoordinador = PoliticasAutorizacionConsolidacion.RolCoordinadorPrograma;
    private const string RolDireccion = PoliticasAutorizacionConsolidacion.RolDireccion;
    private const string RolMiembroComite = PoliticasAutorizacionConsolidacion.RolMiembroComite;
    private const string RolAdminFinanciero = "ADMIN_FINANCIERO";
    private const string RolPersonalizadoOcp = "GESTOR_EVALUACION_CUSTOM";
    private const string PermisoLeerResultados = PoliticasAutorizacionConsolidacion.PermisoLeerResultados;
    private const string PermisoConsolidarEvaluaciones = PoliticasAutorizacionConsolidacion.PermisoConsolidarEvaluaciones;
    private const string PermisoCalificarEvaluaciones = PoliticasAutorizacionConsolidacion.PermisoCalificarEvaluaciones;
    private const string PermisoRegistrarPropia = "evaluaciones:registrar_propia";

    private static readonly DateTimeOffset _fechaBaseUtc = new(2026, 11, 27, 15, 0, 0, TimeSpan.Zero);

    private readonly PostulacionesWebApplicationFactory _fabricaBase;

    public RankingsApiIntegrationTests(PostulacionesWebApplicationFactory fabricaBase)
    {
        _fabricaBase = fabricaBase;
    }

    // HU 9.2 (RF-09 / RN-POS-08): Consultar ranking provisional calcula corte efectivo por cupo y presupuesto con filtro y paginación.
    [Fact]
    public async Task ObtenerRankingHttp_EnEstadoProvisionalConFiltroYPaginacion_Retorna200ConCorteCalculado()
    {
        // Arrange (Stubs de lectura de repositorio y puertos externos MS-PRG)
        var convocatoriaId = UuidV7.Nuevo();
        var programaId = UuidV7.Nuevo();
        var r1 = CrearResultado(convocatoriaId, 95.00m);
        var r2 = CrearResultado(convocatoriaId, 88.50m);
        var r3 = CrearResultado(convocatoriaId, 82.00m);

        var repoRanking = Substitute.For<IRankingConvocatoriaRepository>();
        repoRanking.ListarPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns([r1, r2, r3]);

        var disponibilidadClient = CrearStubDisponibilidad(
            convocatoriaId,
            programaId,
            cuposAsignados: 3,
            cuposDisponibles: 2,
            presupuestoBruto: 10000.00m,
            presupuestoRenovaciones: 2000.00m);

        var proveedorMonto = CrearStubMontos(
            convocatoriaId,
            programaId,
            new Dictionary<Guid, decimal>
            {
                [r1.PostulacionId] = 1000.00m,
                [r2.PostulacionId] = 1000.00m,
                [r3.PostulacionId] = 1000.00m
            });

        using var fabrica = CrearFabrica(
            repoRanking: repoRanking,
            disponibilidadClient: disponibilidadClient,
            proveedorMonto: proveedorMonto);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            UuidV7.Nuevo(),
            roles: [RolDireccion],
            permisos: [PermisoLeerResultados]);

        // Act
        var respuesta = await cliente.GetAsync(
            $"/api/v1/rankings/convocatorias/{convocatoriaId}?clasificacion=DENTRO_DE_CUPO&pagina=1&tamano=10");
        var dto = await respuesta.Content.ReadFromJsonAsync<RankingConvocatoriaDto>();

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        dto.Should().NotBeNull();
        dto!.ConvocatoriaId.Should().Be(convocatoriaId);
        dto.EstadoRanking.Should().Be("PROVISIONAL");
        dto.TotalPostulantes.Should().Be(3);
        dto.TotalDentroDeCupo.Should().Be(2);
        dto.TotalListaDeEspera.Should().Be(1);
        dto.Elementos.Total.Should().Be(2);
        dto.Elementos.Items.Should().HaveCount(2);
        dto.Elementos.Items.Select(e => e.PostulacionId).Should().Equal(r1.PostulacionId, r2.PostulacionId);
        dto.Elementos.Items.Should().OnlyContain(e => e.Clasificacion == "DENTRO_DE_CUPO");
        dto.Disponibilidad.Should().NotBeNull();
        dto.Disponibilidad!.CuposDisponiblesEfectivos.Should().Be(2);
        dto.Disponibilidad.PresupuestoDisponibleEfectivo.Should().Be(8000.00m);
    }

    // HU 9.2 (RF-09 / RN-POS-08): Consultar ranking confirmado devuelve fotografía inmutable sin consultar disponibilidad externa.
    [Fact]
    public async Task ObtenerRankingHttp_EnEstadoConfirmado_Retorna200ConFotografiaInmutableSinConsultarMsPrg()
    {
        // Arrange (Stub de ranking confirmado + Dummy verificado de disponibilidad)
        var convocatoriaId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var r1 = CrearResultado(convocatoriaId, 95.00m);
        var r2 = CrearResultado(convocatoriaId, 82.00m);
        r1.ConfirmarRanking(1, 1500.00m, ClasificacionRanking.DentroDeCupo, _fechaBaseUtc.AddMinutes(-10), coordinadorId);
        r2.ConfirmarRanking(2, 1500.00m, ClasificacionRanking.ListaDeEspera, _fechaBaseUtc.AddMinutes(-10), coordinadorId);

        var repoRanking = Substitute.For<IRankingConvocatoriaRepository>();
        repoRanking.ListarPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns([r1, r2]);
        var disponibilidadDummy = Substitute.For<IDisponibilidadRankingClient>();

        using var fabrica = CrearFabrica(repoRanking: repoRanking, disponibilidadClient: disponibilidadDummy);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            UuidV7.Nuevo(),
            roles: [RolDireccion],
            permisos: [PermisoLeerResultados]);

        // Act
        var respuesta = await cliente.GetAsync($"/api/v1/rankings/convocatorias/{convocatoriaId}");
        var dto = await respuesta.Content.ReadFromJsonAsync<RankingConvocatoriaDto>();

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        dto.Should().NotBeNull();
        dto!.EstadoRanking.Should().Be("CONFIRMADO");
        dto.Disponibilidad.Should().BeNull();
        dto.ConfirmadoPorUsuarioId.Should().Be(coordinadorId);
        dto.TotalDentroDeCupo.Should().Be(1);
        dto.TotalListaDeEspera.Should().Be(1);
        disponibilidadDummy.ReceivedCalls().Should().BeEmpty();
    }

    // HU 9.2 (RF-09 / RN-POS-08): Confirmar ranking válido persiste confirmación atómica y retorna 200 con posiciones asignadas.
    [Theory]
    [InlineData("2026-12-31", HttpStatusCode.Conflict)]
    [InlineData("2027-01-01", HttpStatusCode.OK)]
    public async Task ConfirmarRankingHttp_RelojDesarrolloRespetaLaVentana(string fecha, HttpStatusCode esperado)
    {
        var convocatoria = UuidV7.Nuevo();
        var programa = UuidV7.Nuevo();
        var resultado = CrearResultado(convocatoria, 93.63m);
        var repo = Substitute.For<IRankingConvocatoriaRepository>();
        repo.ListarParaConfirmarPorConvocatoriaAsync(convocatoria, Arg.Any<CancellationToken>()).Returns([resultado]);
        var ventanas = Substitute.For<IConvocatoriaEvaluacionClient>();
        ventanas.ObtenerVentanaRevisionAsync(convocatoria, Arg.Any<CancellationToken>())
            .Returns(new VentanaRevisionConvocatoria(convocatoria, EstadoConvocatoriaExterna.Publicada,
                new DateTimeOffset(2026, 12, 29, 4, 0, 0, TimeSpan.Zero),
                new DateTimeOffset(2027, 1, 1, 3, 59, 59, TimeSpan.Zero)));
        var uow = Substitute.For<IUnitOfWork>();
        using var fabrica = CrearFabrica(repoRanking: repo, convocatoriaClient: ventanas,
            disponibilidadClient: CrearStubDisponibilidad(convocatoria, programa, 5, 9, 48000m, 0m),
            proveedorMonto: CrearStubMontos(convocatoria, programa, new Dictionary<Guid, decimal>
            {
                [resultado.PostulacionId] = 1000m
            }), uow: uow, fechaRevision: fecha);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica, UuidV7.Nuevo(), roles: [RolCoordinador], permisos: [PermisoConsolidarEvaluaciones]);
        using var respuesta = await cliente.PostAsync($"/api/v1/rankings/convocatorias/{convocatoria}/confirmar", null);
        respuesta.StatusCode.Should().Be(esperado);
        if (esperado == HttpStatusCode.Conflict)
        {
            (await respuesta.Content.ReadAsStringAsync()).Should().Contain("PERIODO_REVISION_ABIERTO");
            await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
        }
        else
        {
            var dto = await respuesta.Content.ReadFromJsonAsync<RankingConvocatoriaDto>();
            dto!.FechaConfirmacionRanking!.Value.UtcDateTime.Date.Should().Be(new DateTime(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc));
            await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
        }
    }

    [Fact]
    public async Task ConfirmarRankingHttp_ConPrecondicionesCumplidas_Retorna200YPersisteConfirmacionAtomica()
    {
        // Arrange (Stubs de lectura + Mock de UnitOfWork + reloj fijo)
        var convocatoriaId = UuidV7.Nuevo();
        var programaId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var r1 = CrearResultado(convocatoriaId, 95.00m);
        var r2 = CrearResultado(convocatoriaId, 82.00m);

        var repoRanking = Substitute.For<IRankingConvocatoriaRepository>();
        repoRanking.ListarParaConfirmarPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns([r1, r2]);

        var repoEstado = Substitute.For<IConsultaEstadoEvaluacionesConvocatoriaRepository>();
        repoEstado.ExistenEvaluacionesPendientesOSinConsolidarAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(false);

        var convocatoriaClient = CrearStubVentanaCerrada(convocatoriaId);
        var disponibilidadClient = CrearStubDisponibilidad(
            convocatoriaId,
            programaId,
            cuposAsignados: 1,
            cuposDisponibles: 1,
            presupuestoBruto: 5000.00m,
            presupuestoRenovaciones: 0.00m);
        var proveedorMonto = CrearStubMontos(
            convocatoriaId,
            programaId,
            new Dictionary<Guid, decimal>
            {
                [r1.PostulacionId] = 1500.00m,
                [r2.PostulacionId] = 1500.00m
            });
        var uow = Substitute.For<IUnitOfWork>();

        using var fabrica = CrearFabrica(
            repoRanking: repoRanking,
            repoEstadoEvaluaciones: repoEstado,
            convocatoriaClient: convocatoriaClient,
            disponibilidadClient: disponibilidadClient,
            proveedorMonto: proveedorMonto,
            uow: uow);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            coordinadorId,
            roles: [RolCoordinador],
            permisos: [PermisoConsolidarEvaluaciones]);

        // Act
        var respuesta = await cliente.PostAsync(
            $"/api/v1/rankings/convocatorias/{convocatoriaId}/confirmar",
            content: null);
        var dto = await respuesta.Content.ReadFromJsonAsync<RankingConvocatoriaDto>();

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        dto.Should().NotBeNull();
        dto!.EstadoRanking.Should().Be("CONFIRMADO");
        dto.ConfirmadoPorUsuarioId.Should().Be(coordinadorId);
        dto.FechaConfirmacionRanking.Should().Be(_fechaBaseUtc);
        dto.TotalDentroDeCupo.Should().Be(1);
        dto.TotalListaDeEspera.Should().Be(1);
        dto.Elementos.Items[0].PosicionRanking.Should().Be(1);
        dto.Elementos.Items[0].Clasificacion.Should().Be("DENTRO_DE_CUPO");
        dto.Elementos.Items[1].PosicionRanking.Should().Be(2);
        dto.Elementos.Items[1].Clasificacion.Should().Be("LISTA_DE_ESPERA");
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // HU 9.2 (RF-09 / DEC-08): Consulta interna de adjudicabilidad retorna true solo en CONFIRMADO + DENTRO_DE_CUPO y motivo en los demás casos.
    [Fact]
    public async Task ConsultarAdjudicabilidadInternaHttp_SegunEstadoYClasificacion_Retorna200ConResultadoEsperado()
    {
        // Arrange (Stub de resultados en los tres estados posibles)
        var convocatoriaId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();

        var confirmadoDentro = CrearResultado(convocatoriaId, 95.00m);
        confirmadoDentro.ConfirmarRanking(1, 1500.00m, ClasificacionRanking.DentroDeCupo, _fechaBaseUtc.AddMinutes(-5), coordinadorId);

        var provisional = CrearResultado(convocatoriaId, 90.00m);

        var confirmadoEspera = CrearResultado(convocatoriaId, 78.00m);
        confirmadoEspera.ConfirmarRanking(4, 1200.00m, ClasificacionRanking.ListaDeEspera, _fechaBaseUtc.AddMinutes(-5), coordinadorId);

        var repoResultados = Substitute.For<IResultadoConsolidadoRepository>();
        repoResultados.ObtenerPorPostulacionAsync(confirmadoDentro.PostulacionId, Arg.Any<CancellationToken>())
            .Returns(confirmadoDentro);
        repoResultados.ObtenerPorPostulacionAsync(provisional.PostulacionId, Arg.Any<CancellationToken>())
            .Returns(provisional);
        repoResultados.ObtenerPorPostulacionAsync(confirmadoEspera.PostulacionId, Arg.Any<CancellationToken>())
            .Returns(confirmadoEspera);

        using var fabrica = CrearFabrica(repoResultados: repoResultados);
        using var clienteServicio = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            UuidV7.Nuevo(),
            scopes: [PoliticasAutorizacionConsolidacion.ScopeLecturaInterna]);

        // Act
        var respAdjudicable = await clienteServicio.GetAsync($"/internal/v1/postulaciones/{confirmadoDentro.PostulacionId}/adjudicable");
        var dtoAdjudicable = await respAdjudicable.Content.ReadFromJsonAsync<AdjudicabilidadPostulacionDto>();

        var respProvisional = await clienteServicio.GetAsync($"/internal/v1/postulaciones/{provisional.PostulacionId}/adjudicable");
        var dtoProvisional = await respProvisional.Content.ReadFromJsonAsync<AdjudicabilidadPostulacionDto>();

        var respListaEspera = await clienteServicio.GetAsync($"/internal/v1/postulaciones/{confirmadoEspera.PostulacionId}/adjudicable");
        var dtoListaEspera = await respListaEspera.Content.ReadFromJsonAsync<AdjudicabilidadPostulacionDto>();

        // Assert
        respAdjudicable.StatusCode.Should().Be(HttpStatusCode.OK);
        dtoAdjudicable!.Adjudicable.Should().BeTrue();
        dtoAdjudicable.EstadoConfirmacionRanking.Should().Be("CONFIRMADO");
        dtoAdjudicable.Clasificacion.Should().Be("DENTRO_DE_CUPO");
        dtoAdjudicable.PosicionRanking.Should().Be(1);
        dtoAdjudicable.MontoEstimadoBeca.Should().Be(1500.00m);
        dtoAdjudicable.MotivoNoAdjudicable.Should().BeNull();

        respProvisional.StatusCode.Should().Be(HttpStatusCode.OK);
        dtoProvisional!.Adjudicable.Should().BeFalse();
        dtoProvisional.MotivoNoAdjudicable.Should().Be("RANKING_NO_CONFIRMADO");

        respListaEspera.StatusCode.Should().Be(HttpStatusCode.OK);
        dtoListaEspera!.Adjudicable.Should().BeFalse();
        dtoListaEspera.MotivoNoAdjudicable.Should().Be("FUERA_DE_CUPO_EN_LISTA_DE_ESPERA");
    }

    // HU 9.2 (RF-09): Parámetros inválidos en consulta, confirmación o adjudicabilidad retornan 400 RANKING_INVALIDO.
    [Theory]
    [InlineData("GET", "/api/v1/rankings/convocatorias/00000000-0000-0000-0000-000000000000")]
    [InlineData("GET", "/api/v1/rankings/convocatorias/11111111-1111-7111-8111-111111111111?clasificacion=INVALIDA")]
    [InlineData("GET", "/api/v1/rankings/convocatorias/11111111-1111-7111-8111-111111111111?pagina=0")]
    [InlineData("GET", "/api/v1/rankings/convocatorias/11111111-1111-7111-8111-111111111111?tamano=101")]
    [InlineData("POST", "/api/v1/rankings/convocatorias/00000000-0000-0000-0000-000000000000/confirmar")]
    [InlineData("GET", "/internal/v1/postulaciones/00000000-0000-0000-0000-000000000000/adjudicable")]
    public async Task EndpointsRankingHttp_ConParametrosInvalidos_Retornan400RankingInvalido(
        string metodo,
        string ruta)
    {
        // Arrange
        using var fabrica = CrearFabrica();
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            UuidV7.Nuevo(),
            roles: [RolCoordinador],
            permisos: [PermisoLeerResultados, PermisoConsolidarEvaluaciones]);

        // Act
        var respuesta = await EnviarSolicitudAsync(cliente, metodo, ruta, cuerpoJson: null);

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        await VerificarCodigoErrorAsync(respuesta, RankingInvalidoException.CodigoError);
    }

    // HU 9.2 (RF-09): Consultar ranking de convocatoria inexistente retorna 404 CONVOCATORIA_NO_ENCONTRADA.
    [Fact]
    public async Task ObtenerRankingHttp_CuandoConvocatoriaNoExiste_Retorna404ConvocatoriaNoEncontrada()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var repoRanking = Substitute.For<IRankingConvocatoriaRepository>();
        repoRanking.ListarPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns([]);
        var disponibilidadClient = Substitute.For<IDisponibilidadRankingClient>();
        disponibilidadClient.ObtenerDisponibilidadPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns((DisponibilidadProgramaRanking?)null);

        using var fabrica = CrearFabrica(repoRanking: repoRanking, disponibilidadClient: disponibilidadClient);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            UuidV7.Nuevo(),
            roles: [RolCoordinador],
            permisos: [PermisoLeerResultados]);

        // Act
        var respuesta = await cliente.GetAsync($"/api/v1/rankings/convocatorias/{convocatoriaId}");

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        await VerificarCodigoErrorAsync(respuesta, ConvocatoriaNoEncontradaException.CodigoError);
    }

    // HU 9.2 (RF-09): Consultar adjudicabilidad de postulación inexistente retorna 404 RESULTADO_CONSOLIDADO_NO_ENCONTRADO.
    [Fact]
    public async Task ConsultarAdjudicabilidadInternaHttp_CuandoResultadoNoExiste_Retorna404ResultadoNoEncontrado()
    {
        // Arrange
        var postulacionId = UuidV7.Nuevo();
        var repoResultados = Substitute.For<IResultadoConsolidadoRepository>();
        repoResultados.ObtenerPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns((ResultadoConsolidadoRanking?)null);

        using var fabrica = CrearFabrica(repoResultados: repoResultados);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteAutenticado(fabrica, UuidV7.Nuevo(), RolCoordinador);

        // Act
        var respuesta = await cliente.GetAsync($"/internal/v1/postulaciones/{postulacionId}/adjudicable");

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        await VerificarCodigoErrorAsync(respuesta, ResultadoConsolidadoNoEncontradoException.CodigoError);
    }

    // HU 9.2 (RF-09): Confirmar ranking sin resultados consolidados retorna 422 RANKING_SIN_RESULTADOS.
    [Fact]
    public async Task ConfirmarRankingHttp_SinResultadosConsolidados_Retorna422RankingSinResultados()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var repoRanking = Substitute.For<IRankingConvocatoriaRepository>();
        repoRanking.ListarParaConfirmarPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns([]);

        using var fabrica = CrearFabrica(repoRanking: repoRanking);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            UuidV7.Nuevo(),
            roles: [RolCoordinador],
            permisos: [PermisoConsolidarEvaluaciones]);

        // Act
        var respuesta = await cliente.PostAsync(
            $"/api/v1/rankings/convocatorias/{convocatoriaId}/confirmar",
            content: null);

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await VerificarCodigoErrorAsync(respuesta, RankingSinResultadosConsolidadosException.CodigoError);
    }

    // HU 9.2 (RF-09): Confirmar ranking con evaluaciones pendientes retorna 409 EVALUACIONES_PENDIENTES.
    [Fact]
    public async Task ConfirmarRankingHttp_ConEvaluacionesPendientes_Retorna409EvaluacionesPendientes()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var repoRanking = Substitute.For<IRankingConvocatoriaRepository>();
        repoRanking.ListarParaConfirmarPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns([CrearResultado(convocatoriaId, 90.00m)]);

        var repoEstado = Substitute.For<IConsultaEstadoEvaluacionesConvocatoriaRepository>();
        repoEstado.ExistenEvaluacionesPendientesOSinConsolidarAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(true);

        using var fabrica = CrearFabrica(repoRanking: repoRanking, repoEstadoEvaluaciones: repoEstado);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            UuidV7.Nuevo(),
            roles: [RolCoordinador],
            permisos: [PermisoConsolidarEvaluaciones]);

        // Act
        var respuesta = await cliente.PostAsync(
            $"/api/v1/rankings/convocatorias/{convocatoriaId}/confirmar",
            content: null);

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        await VerificarCodigoErrorAsync(respuesta, EvaluacionesPendientesParaConsolidarException.CodigoError);
    }

    // HU 9.2 (RF-09 / RN-POS-08): Confirmar ranking con empate en línea de corte retorna 422 EMPATES_SIN_RESOLVER.
    [Fact]
    public async Task ConfirmarRankingHttp_ConEmpateEnLineaDeCorte_Retorna422EmpatesSinResolver()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var programaId = UuidV7.Nuevo();
        var r1 = CrearResultado(convocatoriaId, 90.00m);
        var r2 = CrearResultado(convocatoriaId, 90.00m);

        var repoRanking = Substitute.For<IRankingConvocatoriaRepository>();
        repoRanking.ListarParaConfirmarPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns([r1, r2]);
        var repoEstado = Substitute.For<IConsultaEstadoEvaluacionesConvocatoriaRepository>();
        repoEstado.ExistenEvaluacionesPendientesOSinConsolidarAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(false);

        using var fabrica = CrearFabrica(
            repoRanking: repoRanking,
            repoEstadoEvaluaciones: repoEstado,
            convocatoriaClient: CrearStubVentanaCerrada(convocatoriaId),
            disponibilidadClient: CrearStubDisponibilidad(convocatoriaId, programaId, 1, 1, 5000.00m, 0.00m),
            proveedorMonto: CrearStubMontos(convocatoriaId, programaId, new Dictionary<Guid, decimal>
            {
                [r1.PostulacionId] = 1000.00m,
                [r2.PostulacionId] = 1000.00m
            }));
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            UuidV7.Nuevo(),
            roles: [RolCoordinador],
            permisos: [PermisoConsolidarEvaluaciones]);

        // Act
        var respuesta = await cliente.PostAsync(
            $"/api/v1/rankings/convocatorias/{convocatoriaId}/confirmar",
            content: null);

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await VerificarCodigoErrorAsync(respuesta, EmpatesSinResolverEnCorteException.CodigoError);
    }

    // HU 9.2 (RF-09 / RN-POS-08): Discrepancia sin revisar dentro de corte bloquea con 422 y confirma con 200 al enviar acuse explícito.
    [Fact]
    public async Task ConfirmarRankingHttp_ConDiscrepanciaSinRevisarEnCorte_ExigeAcuseExplicitoYConfirmaConAcuse()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var programaId = UuidV7.Nuevo();
        var r1 = CrearResultado(convocatoriaId, 90.00m, alertaDiscrepancia: true, discrepanciaRevisada: false);
        var r2 = CrearResultado(convocatoriaId, 80.00m);

        var repoRanking = Substitute.For<IRankingConvocatoriaRepository>();
        repoRanking.ListarParaConfirmarPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns([r1, r2]);
        var repoEstado = Substitute.For<IConsultaEstadoEvaluacionesConvocatoriaRepository>();
        repoEstado.ExistenEvaluacionesPendientesOSinConsolidarAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(false);

        using var fabrica = CrearFabrica(
            repoRanking: repoRanking,
            repoEstadoEvaluaciones: repoEstado,
            convocatoriaClient: CrearStubVentanaCerrada(convocatoriaId),
            disponibilidadClient: CrearStubDisponibilidad(convocatoriaId, programaId, 1, 1, 5000.00m, 0.00m),
            proveedorMonto: CrearStubMontos(convocatoriaId, programaId, new Dictionary<Guid, decimal>
            {
                [r1.PostulacionId] = 1000.00m,
                [r2.PostulacionId] = 1000.00m
            }));
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            UuidV7.Nuevo(),
            roles: [RolCoordinador],
            permisos: [PermisoConsolidarEvaluaciones]);

        // Act
        var respSinAcuse = await cliente.PostAsJsonAsync(
            $"/api/v1/rankings/convocatorias/{convocatoriaId}/confirmar",
            new { confirmarConAdvertenciaDiscrepancias = false });
        var respConAcuse = await cliente.PostAsJsonAsync(
            $"/api/v1/rankings/convocatorias/{convocatoriaId}/confirmar",
            new { confirmarConAdvertenciaDiscrepancias = true });

        // Assert
        respSinAcuse.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await VerificarCodigoErrorAsync(respSinAcuse, DiscrepanciasSinRevisarEnCorteException.CodigoError);
        respConAcuse.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // HU 9.2 (RF-09 / DEC-08): Política fail-closed retorna 503 DEPENDENCIA_NO_DISPONIBLE cuando MS-PRG falla.
    [Fact]
    public async Task ObtenerRankingHttp_CuandoMsPrgNoEstaDisponible_Retorna503DependenciaNoDisponible()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var repoRanking = Substitute.For<IRankingConvocatoriaRepository>();
        repoRanking.ListarPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns([]);
        var disponibilidadClient = Substitute.For<IDisponibilidadRankingClient>();
        disponibilidadClient
            .When(c => c.ObtenerDisponibilidadPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>()))
            .Do(_ => throw new DependenciaNoDisponibleException());

        using var fabrica = CrearFabrica(repoRanking: repoRanking, disponibilidadClient: disponibilidadClient);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            UuidV7.Nuevo(),
            roles: [RolCoordinador],
            permisos: [PermisoLeerResultados]);

        // Act
        var respuesta = await cliente.GetAsync($"/api/v1/rankings/convocatorias/{convocatoriaId}");

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        await VerificarCodigoErrorAsync(respuesta, DependenciaNoDisponibleException.CodigoError);
    }

    // HU 9.2 (RF-09 / DEC-08): Política ConsultaAdjudicabilidadInterna autoriza roles permitidos y credenciales de servicio válidas.
    [Theory]
    [InlineData("roles", RolCoordinador, true)]
    [InlineData("roles", RolDireccion, true)]
    [InlineData("scope", "openid postulaciones.internal.read profile", true)]
    [InlineData("scp", PoliticasAutorizacionConsolidacion.ScopeLecturaInterna, true)]
    [InlineData("permissions", PoliticasAutorizacionConsolidacion.PermisoLecturaInterna, true)]
    [InlineData("roles", RolMiembroComite, false)]
    [InlineData("roles", RolAdminFinanciero, false)]
    [InlineData("scope", "postulaciones.internal.write", false)]
    public async Task PoliticaConsultaAdjudicabilidadInterna_EvaluadaPorCredencial_AplicaMatrizAutorizacionEsperada(
        string tipoClaim,
        string valorClaim,
        bool autorizadoEsperado)
    {
        // Arrange
        using var scope = _fabricaBase.Services.CreateScope();
        var proveedorPoliticas = scope.ServiceProvider.GetRequiredService<IAuthorizationPolicyProvider>();
        var servicioAutorizacion = scope.ServiceProvider.GetRequiredService<IAuthorizationService>();
        var politica = await proveedorPoliticas.GetPolicyAsync(
            PoliticasAutorizacionConsolidacion.ConsultaAdjudicabilidadInterna);
        var principal = CrearPrincipalConClaim(tipoClaim, valorClaim);

        // Act
        var resultado = await servicioAutorizacion.AuthorizeAsync(principal, resource: null, politica!);

        // Assert
        politica.Should().NotBeNull();
        resultado.Succeeded.Should().Be(autorizadoEsperado);
    }

    // HU 9.2 y HU 37.1 (RF-09 / PBAC): Coordinador con permisos PBAC y rol interno accede con 200 a consulta, confirmación y adjudicabilidad interna.
    [Fact]
    public async Task EndpointsRankingHttp_ConPermisosPbacYRolInterno_PermitenAccesoEnLosTresEndpoints()
    {
        // Arrange
        var (convocatoriaId, postulacionId, fabrica) = CrearFabricaConEscenarioActivo();
        using var fabricaActiva = fabrica;
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabricaActiva,
            UuidV7.Nuevo(),
            roles: [RolCoordinador],
            permisos: [PermisoLeerResultados, PermisoConsolidarEvaluaciones]);

        // Act
        var respObtenerRanking = await cliente.GetAsync($"/api/v1/rankings/convocatorias/{convocatoriaId}");
        var respConfirmarRanking = await cliente.PostAsync($"/api/v1/rankings/convocatorias/{convocatoriaId}/confirmar", content: null);
        var respAdjudicabilidad = await cliente.GetAsync($"/internal/v1/postulaciones/{postulacionId}/adjudicable");

        // Assert
        respObtenerRanking.StatusCode.Should().Be(HttpStatusCode.OK);
        respConfirmarRanking.StatusCode.Should().Be(HttpStatusCode.OK);
        respAdjudicabilidad.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // HU 37.1 (RF-09 / OCP): Roles personalizados portando evaluaciones:leer_resultados o evaluaciones:consolidar acceden a rankings públicos sin nombres de rol fijos.
    [Fact]
    public async Task EndpointsRankingHttp_ConRolPersonalizadoOcpYPermisosPbac_PermitenLecturaYConfirmacion()
    {
        // Arrange
        var (convocatoriaId, _, fabrica) = CrearFabricaConEscenarioActivo();
        using var fabricaActiva = fabrica;
        using var clienteLecturaOcp = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabricaActiva,
            UuidV7.Nuevo(),
            roles: [RolPersonalizadoOcp],
            permisos: [PermisoLeerResultados]);
        using var clienteConsolidacionOcp = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabricaActiva,
            UuidV7.Nuevo(),
            roles: [RolPersonalizadoOcp],
            permisos: [PermisoConsolidarEvaluaciones]);

        // Act
        var respObtenerRanking = await clienteLecturaOcp.GetAsync($"/api/v1/rankings/convocatorias/{convocatoriaId}");
        var respConfirmarRanking = await clienteConsolidacionOcp.PostAsync(
            $"/api/v1/rankings/convocatorias/{convocatoriaId}/confirmar",
            content: null);

        // Assert
        respObtenerRanking.StatusCode.Should().Be(HttpStatusCode.OK);
        respConfirmarRanking.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // HU 9.2 y HU 37.1 (RF-09 / PBAC): Usuario con evaluaciones:leer_resultados (sin evaluaciones:consolidar) consulta ranking y adjudicabilidad (200) y recibe 403 al confirmar.
    [Fact]
    public async Task EndpointsRankingHttp_ConSoloPermisoLeerResultados_PermitenLecturasYDenieganConfirmacionCon403()
    {
        // Arrange
        var (convocatoriaId, postulacionId, fabrica) = CrearFabricaConEscenarioActivo();
        using var fabricaActiva = fabrica;
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabricaActiva,
            UuidV7.Nuevo(),
            roles: [RolDireccion],
            permisos: [PermisoLeerResultados]);

        // Act
        var respObtenerRanking = await cliente.GetAsync($"/api/v1/rankings/convocatorias/{convocatoriaId}");
        var respAdjudicabilidad = await cliente.GetAsync($"/internal/v1/postulaciones/{postulacionId}/adjudicable");
        var respConfirmarRanking = await cliente.PostAsync($"/api/v1/rankings/convocatorias/{convocatoriaId}/confirmar", content: null);

        // Assert
        respObtenerRanking.StatusCode.Should().Be(HttpStatusCode.OK);
        respAdjudicabilidad.StatusCode.Should().Be(HttpStatusCode.OK);
        await VerificarPermisoDenegadoAsync(respConfirmarRanking);
    }

    // HU 9.2 (RF-09 / DEC-08): Service Token válido accede al endpoint interno de adjudicabilidad (200) y recibe 403 en endpoints públicos de ranking.
    [Theory]
    [InlineData("scope", PoliticasAutorizacionConsolidacion.ScopeLecturaInterna)]
    [InlineData("scp", PoliticasAutorizacionConsolidacion.ScopeLecturaInterna)]
    [InlineData("permissions", PoliticasAutorizacionConsolidacion.PermisoLecturaInterna)]
    public async Task EndpointsRankingHttp_ConTokenDeServicioValido_PermitenAdjudicabilidadYDenieganRankingPublicoCon403(
        string tipoClaim,
        string valorClaim)
    {
        // Arrange
        var (convocatoriaId, postulacionId, fabrica) = CrearFabricaConEscenarioActivo();
        using var fabricaActiva = fabrica;
        using var cliente = CrearClienteConCredencialServicio(fabricaActiva, tipoClaim, valorClaim);

        // Act
        var respAdjudicabilidad = await cliente.GetAsync($"/internal/v1/postulaciones/{postulacionId}/adjudicable");
        var respObtenerRanking = await cliente.GetAsync($"/api/v1/rankings/convocatorias/{convocatoriaId}");
        var respConfirmarRanking = await cliente.PostAsJsonAsync(
            $"/api/v1/rankings/convocatorias/{convocatoriaId}/confirmar",
            new { confirmarConAdvertenciaDiscrepancias = false });

        // Assert
        respAdjudicabilidad.StatusCode.Should().Be(HttpStatusCode.OK);
        await VerificarPermisoDenegadoAsync(respObtenerRanking);
        await VerificarPermisoDenegadoAsync(respConfirmarRanking);
    }

    // HU 9.2 y HU 37.1 (RF-09 / PBAC): Roles legados sin permissions, permisos cruzados y evaluaciones:registrar_propia reciben 403 PERMISO_DENEGADO.
    [Theory]
    [InlineData(RolCoordinador, new string[0], "GET", "/api/v1/rankings/convocatorias/11111111-1111-7111-8111-111111111111")]
    [InlineData(RolCoordinador, new string[0], "POST", "/api/v1/rankings/convocatorias/11111111-1111-7111-8111-111111111111/confirmar")]
    [InlineData(RolDireccion, new string[0], "GET", "/api/v1/rankings/convocatorias/11111111-1111-7111-8111-111111111111")]
    [InlineData(RolDireccion, new string[0], "POST", "/api/v1/rankings/convocatorias/11111111-1111-7111-8111-111111111111/confirmar")]
    [InlineData(RolMiembroComite, new[] { PermisoCalificarEvaluaciones }, "GET", "/api/v1/rankings/convocatorias/11111111-1111-7111-8111-111111111111")]
    [InlineData(RolMiembroComite, new[] { PermisoCalificarEvaluaciones }, "POST", "/api/v1/rankings/convocatorias/11111111-1111-7111-8111-111111111111/confirmar")]
    [InlineData(RolMiembroComite, new string[0], "GET", "/internal/v1/postulaciones/22222222-2222-7222-8222-222222222222/adjudicable")]
    [InlineData(RolAdminFinanciero, new string[0], "GET", "/api/v1/rankings/convocatorias/11111111-1111-7111-8111-111111111111")]
    [InlineData(RolAdminFinanciero, new string[0], "POST", "/api/v1/rankings/convocatorias/11111111-1111-7111-8111-111111111111/confirmar")]
    [InlineData(RolAdminFinanciero, new string[0], "GET", "/internal/v1/postulaciones/22222222-2222-7222-8222-222222222222/adjudicable")]
    [InlineData(RolPersonalizadoOcp, new[] { PermisoRegistrarPropia }, "GET", "/api/v1/rankings/convocatorias/11111111-1111-7111-8111-111111111111")]
    [InlineData(RolPersonalizadoOcp, new[] { PermisoRegistrarPropia }, "POST", "/api/v1/rankings/convocatorias/11111111-1111-7111-8111-111111111111/confirmar")]
    public async Task EndpointsRankingHttp_SinPermisoRequerido_Retornan403PermisoDenegado(
        string rol,
        string[] permisos,
        string metodo,
        string ruta)
    {
        // Arrange
        using var cliente = CrearClientePruebaAutorizacion(rol, permisos);

        // Act
        var respuesta = await EnviarSolicitudAsync(cliente, metodo, ruta, cuerpoJson: null);

        // Assert
        await VerificarPermisoDenegadoAsync(respuesta);
    }

    // HU 9.2 (RF-09 / RBAC): Sin token de autenticación los 3 endpoints de ranking y adjudicabilidad retornan 401 Unauthorized.
    [Theory]
    [InlineData("GET", "/api/v1/rankings/convocatorias/11111111-1111-7111-8111-111111111111")]
    [InlineData("POST", "/api/v1/rankings/convocatorias/11111111-1111-7111-8111-111111111111/confirmar")]
    [InlineData("GET", "/internal/v1/postulaciones/22222222-2222-7222-8222-222222222222/adjudicable")]
    public async Task EndpointsRankingHttp_SinTokenDeAutenticacion_Retornan401Unauthorized(
        string metodo,
        string ruta)
    {
        // Arrange
        using var cliente = _fabricaBase.CrearClienteAnonimo();

        // Act
        var respuesta = await EnviarSolicitudAsync(cliente, metodo, ruta, cuerpoJson: null);

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    private WebApplicationFactory<Program> CrearFabrica(
        IResultadoConsolidadoRepository? repoResultados = null,
        IRankingConvocatoriaRepository? repoRanking = null,
        IConsultaEstadoEvaluacionesConvocatoriaRepository? repoEstadoEvaluaciones = null,
        IConvocatoriaEvaluacionClient? convocatoriaClient = null,
        IDisponibilidadRankingClient? disponibilidadClient = null,
        IProveedorMontoEstimadoBeca? proveedorMonto = null,
        IUnitOfWork? uow = null,
        string? fechaRevision = null)
    {
        return _fabricaBase.ConConfiguracion(
            servicios =>
            {
                if (fechaRevision is not null)
                {
                    var entorno = Substitute.For<IHostEnvironment>();
                    entorno.EnvironmentName.Returns(Environments.Development);
                    RelojRevision.Configurar(servicios, entorno, fechaRevision);
                }

                PostulacionesWebApplicationFactory.ReemplazarServicio(
                    servicios,
                    repoResultados ?? Substitute.For<IResultadoConsolidadoRepository>());
                PostulacionesWebApplicationFactory.ReemplazarServicio(
                    servicios,
                    repoRanking ?? Substitute.For<IRankingConvocatoriaRepository>());
                PostulacionesWebApplicationFactory.ReemplazarServicio(
                    servicios,
                    repoEstadoEvaluaciones ?? Substitute.For<IConsultaEstadoEvaluacionesConvocatoriaRepository>());
                PostulacionesWebApplicationFactory.ReemplazarServicio(
                    servicios,
                    convocatoriaClient ?? Substitute.For<IConvocatoriaEvaluacionClient>());
                PostulacionesWebApplicationFactory.ReemplazarServicio(
                    servicios,
                    disponibilidadClient ?? Substitute.For<IDisponibilidadRankingClient>());
                PostulacionesWebApplicationFactory.ReemplazarServicio(
                    servicios,
                    proveedorMonto ?? Substitute.For<IProveedorMontoEstimadoBeca>());
                PostulacionesWebApplicationFactory.ReemplazarServicio(
                    servicios,
                    uow ?? Substitute.For<IUnitOfWork>());
            },
            new FakeTimeProvider(_fechaBaseUtc));
    }

    private (Guid ConvocatoriaId, Guid PostulacionId, WebApplicationFactory<Program> Fabrica) CrearFabricaConEscenarioActivo()
    {
        var convocatoriaId = UuidV7.Nuevo();
        var programaId = UuidV7.Nuevo();
        var resultado = CrearResultado(convocatoriaId, 91.00m);

        var repoResultados = Substitute.For<IResultadoConsolidadoRepository>();
        repoResultados.ObtenerPorPostulacionAsync(resultado.PostulacionId, Arg.Any<CancellationToken>())
            .Returns(resultado);

        var repoRanking = Substitute.For<IRankingConvocatoriaRepository>();
        repoRanking.ListarPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns([resultado]);
        repoRanking.ListarParaConfirmarPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns([resultado]);

        var repoEstado = Substitute.For<IConsultaEstadoEvaluacionesConvocatoriaRepository>();
        repoEstado.ExistenEvaluacionesPendientesOSinConsolidarAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(false);

        var fabrica = CrearFabrica(
            repoResultados: repoResultados,
            repoRanking: repoRanking,
            repoEstadoEvaluaciones: repoEstado,
            convocatoriaClient: CrearStubVentanaCerrada(convocatoriaId),
            disponibilidadClient: CrearStubDisponibilidad(convocatoriaId, programaId, 2, 2, 5000.00m, 0.00m),
            proveedorMonto: CrearStubMontos(convocatoriaId, programaId, new Dictionary<Guid, decimal>
            {
                [resultado.PostulacionId] = 1500.00m
            }));

        return (convocatoriaId, resultado.PostulacionId, fabrica);
    }

    private static ResultadoConsolidadoRanking CrearResultado(
        Guid convocatoriaId,
        decimal puntaje,
        bool alertaDiscrepancia = false,
        bool discrepanciaRevisada = false)
    {
        var calculo = new ResultadoCalculoConsolidacion(
            convocatoriaId: convocatoriaId,
            postulacionId: UuidV7.Nuevo(),
            excepcionEvaluadorUnico: false,
            justificacionEvaluadorUnico: null,
            autorizadorExcepcionId: null,
            cantidadEvaluacionesValidas: 2,
            puntajeConsolidado: puntaje,
            diferenciaEntreEvaluadores: alertaDiscrepancia ? 25.00m : 5.00m,
            umbralDiscrepanciaAplicado: 20.00m,
            alertaDiscrepancia: alertaDiscrepancia);

        var resultado = ResultadoConsolidadoRanking.Crear(calculo, _fechaBaseUtc.AddMinutes(-30), UuidV7.Nuevo());

        if (alertaDiscrepancia && discrepanciaRevisada)
        {
            resultado.MarcarDiscrepanciaRevisada(
                "Discrepancia revisada formalmente por coordinación.",
                _fechaBaseUtc.AddMinutes(-15),
                UuidV7.Nuevo());
        }

        return resultado;
    }

    private static IConvocatoriaEvaluacionClient CrearStubVentanaCerrada(Guid convocatoriaId)
    {
        var cliente = Substitute.For<IConvocatoriaEvaluacionClient>();
        cliente.ObtenerVentanaRevisionAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(new VentanaRevisionConvocatoria(
                convocatoriaId,
                EstadoConvocatoriaExterna.Cerrada,
                _fechaBaseUtc.AddDays(-10),
                _fechaBaseUtc.AddMinutes(-5)));
        return cliente;
    }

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

    private HttpClient CrearClientePruebaAutorizacion(string rol, string[] permisos)
        => permisos.Length == 0
            ? _fabricaBase.CrearClienteAutenticado(UuidV7.Nuevo(), rol)
            : _fabricaBase.CrearClienteConClaims(UuidV7.Nuevo(), roles: [rol], permisos: permisos);

    private static ClaimsPrincipal CrearPrincipalConClaim(string tipoClaim, string valorClaim)
    {
        var identidad = new ClaimsIdentity(
            [
                new Claim("sub", UuidV7.Nuevo().ToString()),
                new Claim(tipoClaim, valorClaim)
            ],
            authenticationType: PostulacionesWebApplicationFactory.EsquemaAutenticacionPrueba,
            nameType: "sub",
            roleType: "roles");

        return new ClaimsPrincipal(identidad);
    }

    private static HttpClient CrearClienteConCredencialServicio(
        WebApplicationFactory<Program> fabrica,
        string tipoClaim,
        string valorClaim)
        => tipoClaim switch
        {
            "scope" => PostulacionesWebApplicationFactory.CrearClienteConClaims(fabrica, UuidV7.Nuevo(), scopes: [valorClaim]),
            "permissions" => PostulacionesWebApplicationFactory.CrearClienteConClaims(fabrica, UuidV7.Nuevo(), permisos: [valorClaim]),
            _ => PostulacionesWebApplicationFactory.CrearClienteConClaims(
                fabrica,
                UuidV7.Nuevo(),
                claimsAdicionales: [new KeyValuePair<string, string>(tipoClaim, valorClaim)])
        };

    private static Task<HttpResponseMessage> EnviarSolicitudAsync(
        HttpClient cliente,
        string metodo,
        string ruta,
        string? cuerpoJson)
    {
        var solicitud = new HttpRequestMessage(new HttpMethod(metodo), ruta)
        {
            Content = cuerpoJson is null ? null : new StringContent(cuerpoJson, Encoding.UTF8, "application/json")
        };
        return cliente.SendAsync(solicitud);
    }

    private static async Task VerificarCodigoErrorAsync(HttpResponseMessage respuesta, string codigoEsperado)
    {
        using var documento = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        documento.RootElement.GetProperty("codigo").GetString().Should().Be(codigoEsperado);
    }

    private static async Task VerificarPermisoDenegadoAsync(HttpResponseMessage respuesta)
    {
        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        using var documento = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        documento.RootElement.GetProperty("status").GetInt32().Should().Be((int)HttpStatusCode.Forbidden);
        documento.RootElement.GetProperty("codigo").GetString()
            .Should().Be(ManejadorResultadoAutorizacionRubricas.CodigoPermisoDenegado);
    }
}
