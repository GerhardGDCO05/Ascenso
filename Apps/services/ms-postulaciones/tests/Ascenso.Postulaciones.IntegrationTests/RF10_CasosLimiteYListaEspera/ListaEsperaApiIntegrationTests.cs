using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using Ascenso.Postulaciones.Api.Seguridad;
using Ascenso.Postulaciones.Application.Consolidacion.DTOs;
using Ascenso.Postulaciones.Application.ListaEspera.DTOs;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Consolidacion.Agregados;
using Ascenso.Postulaciones.Domain.Consolidacion.ObjetosValor;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.ListaEspera.Agregados;
using Ascenso.Postulaciones.IntegrationTests.Compartido;
using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Ascenso.Postulaciones.IntegrationTests.RF10_CasosLimiteYListaEspera;

// RF-10 (HU 10.2 y HU 37.1): Integración HTTP de ListaEsperaController, ListaEsperaInternaController y adjudicabilidad interna — consultas paginadas, FIFO, vacantes liberadas, promoción manual asistida, fail-closed 503 y matriz PBAC/Service Token.
public sealed class ListaEsperaApiIntegrationTests : IClassFixture<PostulacionesWebApplicationFactory>
{
    private const string RolCoordinador = PoliticasAutorizacionListaEspera.RolCoordinadorPrograma;
    private const string RolDireccion = PoliticasAutorizacionListaEspera.RolDireccion;
    private const string RolMiembroComite = "MIEMBRO_COMITE";
    private const string RolAdminFinanciero = "ADMIN_FINANCIERO";
    private const string RolPersonalizadoOcp = "GESTOR_EVALUACION_CUSTOM";
    private const string PermisoLeerResultados = PoliticasAutorizacionListaEspera.PermisoLeerResultados;
    private const string PermisoConsolidarEvaluaciones = PoliticasAutorizacionListaEspera.PermisoConsolidarEvaluaciones;
    private const string PermisoCalificarEvaluaciones = PoliticasAutorizacionConsolidacion.PermisoCalificarEvaluaciones;

    private static readonly DateTimeOffset _fechaBaseUtc = new(2026, 11, 27, 14, 0, 0, TimeSpan.Zero);

    private readonly PostulacionesWebApplicationFactory _fabricaBase;

    public ListaEsperaApiIntegrationTests(PostulacionesWebApplicationFactory fabricaBase)
    {
        _fabricaBase = fabricaBase;
    }

    // HU 10.2 (RF-10): Consultar lista de espera retorna 200 con paginación, filtro por estado y contadores globales.
    [Fact]
    public async Task ObtenerListaEsperaHttp_ConFiltroEstadoYPaginacion_Retorna200ConContadoresYElementosFiltrados()
    {
        // Arrange (Stub de repositorio con 3 entradas en los 3 estados)
        var convocatoriaId = UuidV7.Nuevo();
        var programaId = UuidV7.Nuevo();
        var e1 = CrearEntrada(convocatoriaId, programaId, UuidV7.Nuevo(), 1);
        e1.Promover(_fechaBaseUtc.AddHours(-2), UuidV7.Nuevo(), "Promovida");
        var e2 = CrearEntrada(convocatoriaId, programaId, UuidV7.Nuevo(), 2);
        e2.MarcarElegiblePorVacante(_fechaBaseUtc.AddHours(-1), UuidV7.Nuevo());
        var e3 = CrearEntrada(convocatoriaId, programaId, UuidV7.Nuevo(), 3);

        var repoLista = Substitute.For<IEntradaListaEsperaRepository>();
        repoLista.ListarPorConvocatoriaAsync(convocatoriaId, null, Arg.Any<CancellationToken>())
            .Returns([e1, e2, e3]);

        using var fabrica = CrearFabrica(repoLista: repoLista);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            UuidV7.Nuevo(),
            roles: [RolDireccion],
            permisos: [PermisoLeerResultados]);

        // Act
        var respuesta = await cliente.GetAsync(
            $"/api/v1/lista-espera/convocatorias/{convocatoriaId}?estado=ELEGIBLE_POR_VACANTE&pagina=1&tamano=10");
        var dto = await respuesta.Content.ReadFromJsonAsync<ListaEsperaConvocatoriaDto>();

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        dto.Should().NotBeNull();
        dto!.ConvocatoriaId.Should().Be(convocatoriaId);
        dto.TotalEnListaEspera.Should().Be(3);
        dto.TotalPromovidas.Should().Be(1);
        dto.TotalElegiblesPorVacante.Should().Be(1);
        dto.TotalEnEspera.Should().Be(1);
        dto.Entradas.Items.Should().ContainSingle();
        dto.Entradas.Items[0].PosicionOrden.Should().Be(2);
        dto.Entradas.Items[0].Estado.Should().Be("ELEGIBLE_POR_VACANTE");
    }

    // HU 10.2 (RF-10): Parámetros inválidos en consulta pública o registro interno retornan 400 Bad Request.
    [Theory]
    [InlineData("GET", "/api/v1/lista-espera/convocatorias/11111111-1111-7111-8111-111111111111?estado=INEXISTENTE&pagina=0&tamano=200")]
    [InlineData("GET", "/api/v1/lista-espera/convocatorias/00000000-0000-0000-0000-000000000000")]
    [InlineData("GET", "/api/v1/lista-espera/convocatorias/00000000-0000-0000-0000-000000000000/siguiente")]
    [InlineData("POST", "/internal/v1/lista-espera/convocatorias/00000000-0000-0000-0000-000000000000/vacantes-liberadas")]
    public async Task EndpointsListaEsperaHttp_ConParametrosInvalidos_Retornan400BadRequest(
        string metodo,
        string ruta)
    {
        // Arrange
        using var fabrica = CrearFabrica();
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            UuidV7.Nuevo(),
            roles: [RolCoordinador],
            permisos: [PermisoLeerResultados]);

        // Act
        var respuesta = await EnviarSolicitudAsync(cliente, metodo, ruta);

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    // HU 10.2 (RF-10): Obtener siguiente candidato FIFO retorna 200 cuando existe pendiente y 404 LISTA_ESPERA_SIN_CANDIDATOS cuando no hay candidatos.
    [Fact]
    public async Task ObtenerSiguienteCandidatoHttp_ConYSinCandidatosPendientes_Retorna200Y404SinCandidatos()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var convocatoriaVaciaId = UuidV7.Nuevo();
        var siguiente = CrearEntrada(convocatoriaId, UuidV7.Nuevo(), UuidV7.Nuevo(), 2);

        var repoLista = Substitute.For<IEntradaListaEsperaRepository>();
        repoLista.ObtenerSiguientePendientePorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(siguiente);
        repoLista.ObtenerSiguientePendientePorConvocatoriaAsync(convocatoriaVaciaId, Arg.Any<CancellationToken>())
            .Returns((EntradaListaEspera?)null);

        using var fabrica = CrearFabrica(repoLista: repoLista);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            UuidV7.Nuevo(),
            roles: [RolDireccion],
            permisos: [PermisoLeerResultados]);

        // Act
        var resp200 = await cliente.GetAsync($"/api/v1/lista-espera/convocatorias/{convocatoriaId}/siguiente");
        var dto = await resp200.Content.ReadFromJsonAsync<EntradaListaEsperaDto>();
        var resp404 = await cliente.GetAsync($"/api/v1/lista-espera/convocatorias/{convocatoriaVaciaId}/siguiente");

        // Assert
        resp200.StatusCode.Should().Be(HttpStatusCode.OK);
        dto!.Id.Should().Be(siguiente.Id);
        dto.PosicionOrden.Should().Be(2);
        resp404.StatusCode.Should().Be(HttpStatusCode.NotFound);
        await VerificarCodigoErrorAsync(resp404, ListaEsperaSinCandidatosException.CodigoError);
    }

    // HU 10.2 (RF-10): Registrar vacante liberada desde endpoint público marca ELEGIBLE_POR_VACANTE sin promover y retorna 404 sin candidatos.
    [Fact]
    public async Task RegistrarVacanteLiberadaPublicaHttp_ConYSinCandidatos_MarcaElegibleYRetorna404SinCandidatos()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var convocatoriaVaciaId = UuidV7.Nuevo();
        var programaId = UuidV7.Nuevo();
        var e1 = CrearEntrada(convocatoriaId, programaId, UuidV7.Nuevo(), 1);
        var e2 = CrearEntrada(convocatoriaId, programaId, UuidV7.Nuevo(), 2);

        var gestor = CrearStubGestor(convocatoriaId, [e1, e2]);
        ConfigurarGestorVacante(gestor, convocatoriaVaciaId, []);

        using var fabrica = CrearFabrica(gestor: gestor);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            UuidV7.Nuevo(),
            roles: [RolCoordinador],
            permisos: [PermisoConsolidarEvaluaciones]);

        // Act
        var resp200 = await cliente.PostAsJsonAsync(
            $"/api/v1/lista-espera/convocatorias/{convocatoriaId}/vacantes-liberadas",
            new { motivoVacante = "Oferta rechazada por postulante." });
        var dto = await resp200.Content.ReadFromJsonAsync<EntradaListaEsperaDto>();
        var resp404 = await cliente.PostAsync(
            $"/api/v1/lista-espera/convocatorias/{convocatoriaVaciaId}/vacantes-liberadas",
            content: null);

        // Assert
        resp200.StatusCode.Should().Be(HttpStatusCode.OK);
        dto!.Id.Should().Be(e1.Id);
        dto.Estado.Should().Be("ELEGIBLE_POR_VACANTE");
        dto.FechaElegibilidad.Should().Be(_fechaBaseUtc);
        dto.FechaPromocion.Should().BeNull();
        resp404.StatusCode.Should().Be(HttpStatusCode.NotFound);
        await VerificarCodigoErrorAsync(resp404, ListaEsperaSinCandidatosException.CodigoError);
    }

    // HU 10.2 (RF-10 / DEC-08): Endpoint interno con Service Token sin sub registra vacante liberada usando UsuarioSistema.Id y retorna 404 sin candidatos.
    [Fact]
    public async Task RegistrarVacanteLiberadaInternaHttp_ConTokenServicioSinSub_UsaUsuarioSistemaYRetorna404SinCandidatos()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var convocatoriaVaciaId = UuidV7.Nuevo();
        var entrada = CrearEntrada(convocatoriaId, UuidV7.Nuevo(), UuidV7.Nuevo(), 1);

        var gestor = CrearStubGestor(convocatoriaId, [entrada]);
        ConfigurarGestorVacante(gestor, convocatoriaVaciaId, []);

        using var fabrica = CrearFabrica(gestor: gestor);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteTokenServicio(
            fabrica,
            scopes: [PoliticasAutorizacionListaEspera.ScopeEscrituraInterna]);

        // Act
        var resp200 = await cliente.PostAsJsonAsync(
            $"/internal/v1/lista-espera/convocatorias/{convocatoriaId}/vacantes-liberadas",
            new { motivoVacante = "Oferta expirada en MS-BEC." });
        var dto = await resp200.Content.ReadFromJsonAsync<EntradaListaEsperaDto>();
        var resp404 = await cliente.PostAsync(
            $"/internal/v1/lista-espera/convocatorias/{convocatoriaVaciaId}/vacantes-liberadas",
            content: null);

        // Assert
        resp200.StatusCode.Should().Be(HttpStatusCode.OK);
        dto!.Id.Should().Be(entrada.Id);
        dto.Estado.Should().Be("ELEGIBLE_POR_VACANTE");
        dto.FechaElegibilidad.Should().Be(_fechaBaseUtc);
        dto.FechaPromocion.Should().BeNull();
        entrada.UsuarioModificacionId.Should().Be(UsuarioSistema.Id);
        resp404.StatusCode.Should().Be(HttpStatusCode.NotFound);
        await VerificarCodigoErrorAsync(resp404, ListaEsperaSinCandidatosException.CodigoError);
    }

    // HU 10.2 (RF-10 / DEC-08): Consulta interna de adjudicabilidad retorna true para postulación PROMOVIDA y false para ELEGIBLE_POR_VACANTE.
    [Fact]
    public async Task ConsultarAdjudicabilidadInternaHttp_ParaPromovidaYElegiblePorVacante_RetornaEstadoAdjudicableEsperado()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var programaId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var postulacionPromovidaId = UuidV7.Nuevo();
        var postulacionElegibleId = UuidV7.Nuevo();
        var fechaPromocion = new DateTimeOffset(2026, 11, 27, 13, 0, 0, TimeSpan.Zero);

        var resultadoPromovido = CrearResultadoConfirmadoEnListaEspera(convocatoriaId, postulacionPromovidaId, 3, 1200.00m);
        var resultadoElegible = CrearResultadoConfirmadoEnListaEspera(convocatoriaId, postulacionElegibleId, 4, 1100.00m);

        var entradaPromovida = CrearEntrada(convocatoriaId, programaId, postulacionPromovidaId, 1);
        entradaPromovida.Promover(fechaPromocion, coordinadorId, "Promoción aprobada");

        var entradaElegible = CrearEntrada(convocatoriaId, programaId, postulacionElegibleId, 2);
        entradaElegible.MarcarElegiblePorVacante(_fechaBaseUtc.AddHours(-2), UsuarioSistema.Id);

        var repoResultados = Substitute.For<IResultadoConsolidadoRepository>();
        repoResultados.ObtenerPorPostulacionAsync(postulacionPromovidaId, Arg.Any<CancellationToken>())
            .Returns(resultadoPromovido);
        repoResultados.ObtenerPorPostulacionAsync(postulacionElegibleId, Arg.Any<CancellationToken>())
            .Returns(resultadoElegible);

        var repoLista = Substitute.For<IEntradaListaEsperaRepository>();
        repoLista.ObtenerPorPostulacionAsync(postulacionPromovidaId, Arg.Any<CancellationToken>())
            .Returns(entradaPromovida);
        repoLista.ObtenerPorPostulacionAsync(postulacionElegibleId, Arg.Any<CancellationToken>())
            .Returns(entradaElegible);

        using var fabrica = CrearFabrica(repoLista: repoLista, repoResultados: repoResultados);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteTokenServicio(
            fabrica,
            scopes: [PoliticasAutorizacionConsolidacion.ScopeLecturaInterna]);

        // Act
        var respPromovida = await cliente.GetAsync($"/internal/v1/postulaciones/{postulacionPromovidaId}/adjudicable");
        var dtoPromovida = await respPromovida.Content.ReadFromJsonAsync<AdjudicabilidadPostulacionDto>();
        var respElegible = await cliente.GetAsync($"/internal/v1/postulaciones/{postulacionElegibleId}/adjudicable");
        var dtoElegible = await respElegible.Content.ReadFromJsonAsync<AdjudicabilidadPostulacionDto>();

        // Assert
        respPromovida.StatusCode.Should().Be(HttpStatusCode.OK);
        dtoPromovida!.Adjudicable.Should().BeTrue();
        dtoPromovida.MotivoNoAdjudicable.Should().BeNull();
        dtoPromovida.PromovidaDeListaEspera.Should().BeTrue();
        dtoPromovida.EstadoListaEspera.Should().Be("PROMOVIDA");
        dtoPromovida.PosicionListaEspera.Should().Be(1);
        dtoPromovida.FechaPromocionListaEspera.Should().Be(fechaPromocion);
        dtoPromovida.ProgramaBecaId.Should().Be(programaId);

        respElegible.StatusCode.Should().Be(HttpStatusCode.OK);
        dtoElegible!.Adjudicable.Should().BeFalse();
        dtoElegible.MotivoNoAdjudicable.Should().Be("FUERA_DE_CUPO_EN_LISTA_DE_ESPERA");
        dtoElegible.PromovidaDeListaEspera.Should().BeFalse();
        dtoElegible.EstadoListaEspera.Should().Be("ELEGIBLE_POR_VACANTE");
        dtoElegible.PosicionListaEspera.Should().Be(2);
    }

    // HU 10.2 (RF-10): Promoción manual asistida por ID válida promueve a PROMOVIDA y habilita para adjudicación.
    [Fact]
    public async Task PromoverCandidatoPorEntradaHttp_EnOrdenFifoConDisponibilidad_Retorna200YPromueve()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var programaId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var p1 = UuidV7.Nuevo();
        var e1 = CrearEntrada(convocatoriaId, programaId, p1, 1, 1500.00m);
        e1.MarcarElegiblePorVacante(_fechaBaseUtc.AddHours(-1), coordinadorId);

        var gestor = CrearStubGestor(convocatoriaId, [e1]);
        var repoResultados = Substitute.For<IResultadoConsolidadoRepository>();
        repoResultados.ObtenerPorPostulacionAsync(p1, Arg.Any<CancellationToken>())
            .Returns(CrearResultadoConfirmadoEnListaEspera(convocatoriaId, p1, 3, 1500.00m));
        var disponibilidadClient = CrearStubDisponibilidad(convocatoriaId, programaId, cuposDisponibles: 2, presupuestoBruto: 3000.00m, renovaciones: 500.00m);

        using var fabrica = CrearFabrica(gestor: gestor, repoResultados: repoResultados, disponibilidadClient: disponibilidadClient);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            coordinadorId,
            roles: [RolCoordinador],
            permisos: [PermisoConsolidarEvaluaciones]);

        // Act
        var respuesta = await cliente.PostAsJsonAsync(
            $"/api/v1/lista-espera/convocatorias/{convocatoriaId}/entradas/{e1.Id}/promover",
            new { motivoPromocion = "Vacante confirmada por coordinación." });
        var dto = await respuesta.Content.ReadFromJsonAsync<PromocionListaEsperaDto>();

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        dto.Should().NotBeNull();
        dto!.Entrada.Id.Should().Be(e1.Id);
        dto.Entrada.Estado.Should().Be("PROMOVIDA");
        dto.Entrada.PromovidoPorUsuarioId.Should().Be(coordinadorId);
        dto.Entrada.FechaPromocion.Should().Be(_fechaBaseUtc);
        dto.HabilitadaParaAdjudicacion.Should().BeTrue();
    }

    // HU 10.2 (RF-10): Intentar saltar orden FIFO promoviendo posición 2 antes de posición 1 retorna 409 ORDEN_LISTA_ESPERA_VIOLADO.
    [Fact]
    public async Task PromoverCandidatoPorEntradaHttp_AlSaltarOrdenFifo_Retorna409OrdenListaEsperaViolado()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var programaId = UuidV7.Nuevo();
        var e1 = CrearEntrada(convocatoriaId, programaId, UuidV7.Nuevo(), 1, 1500.00m);
        var e2 = CrearEntrada(convocatoriaId, programaId, UuidV7.Nuevo(), 2, 1400.00m);

        using var fabrica = CrearFabrica(gestor: CrearStubGestor(convocatoriaId, [e1, e2]));
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            UuidV7.Nuevo(),
            roles: [RolCoordinador],
            permisos: [PermisoConsolidarEvaluaciones]);

        // Act
        var respuesta = await cliente.PostAsJsonAsync(
            $"/api/v1/lista-espera/convocatorias/{convocatoriaId}/entradas/{e2.Id}/promover",
            new { motivoPromocion = "Intento de salto FIFO" });

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        await VerificarCodigoErrorAsync(respuesta, OrdenListaEsperaVioladoException.CodigoError);
    }

    // HU 10.2 (RF-10): Promover siguiente candidato traduce sin cupo (409), presupuesto insuficiente (422) y fail-closed de MS-PRG (503).
    [Theory]
    [InlineData("SIN_CUPO", HttpStatusCode.Conflict, SinCupoDisponiblePromocionException.CodigoError)]
    [InlineData("SIN_PRESUPUESTO", HttpStatusCode.UnprocessableEntity, PresupuestoInsuficientePromocionException.CodigoError)]
    [InlineData("MS_PRG_CAIDO", HttpStatusCode.ServiceUnavailable, DependenciaNoDisponibleException.CodigoError)]
    public async Task PromoverSiguienteCandidatoHttp_AnteErroresDeDisponibilidadOFailClosed_RetornaEstadoYCodigoEsperado(
        string escenario,
        HttpStatusCode estadoEsperado,
        string codigoEsperado)
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var programaId = UuidV7.Nuevo();
        var p1 = UuidV7.Nuevo();
        var e1 = CrearEntrada(convocatoriaId, programaId, p1, 1, 1800.00m);
        var repoResultados = Substitute.For<IResultadoConsolidadoRepository>();
        repoResultados.ObtenerPorPostulacionAsync(p1, Arg.Any<CancellationToken>())
            .Returns(CrearResultadoConfirmadoEnListaEspera(convocatoriaId, p1, 3, 1800.00m));

        var disponibilidadClient = CrearStubDisponibilidadPorEscenario(convocatoriaId, programaId, escenario);

        using var fabrica = CrearFabrica(
            gestor: CrearStubGestor(convocatoriaId, [e1]),
            repoResultados: repoResultados,
            disponibilidadClient: disponibilidadClient);
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            UuidV7.Nuevo(),
            roles: [RolCoordinador],
            permisos: [PermisoConsolidarEvaluaciones]);

        // Act
        var respuesta = await cliente.PostAsync(
            $"/api/v1/lista-espera/convocatorias/{convocatoriaId}/promover-siguiente",
            content: null);

        // Assert
        respuesta.StatusCode.Should().Be(estadoEsperado);
        await VerificarCodigoErrorAsync(respuesta, codigoEsperado);
    }

    // HU 10.2 y HU 37.1 (RF-10 / PBAC / DEC-08): Políticas públicas aplican PBAC estricto y RegistroVacanteListaEsperaInterna conserva roles/scopes internos intactos.
    [Theory]
    [InlineData(PoliticasAutorizacionListaEspera.ConsultaListaEspera, "permissions", PermisoLeerResultados, true)]
    [InlineData(PoliticasAutorizacionListaEspera.ConsultaListaEspera, "permissions", PermisoConsolidarEvaluaciones, false)]
    [InlineData(PoliticasAutorizacionListaEspera.ConsultaListaEspera, "roles", RolCoordinador, false)]
    [InlineData(PoliticasAutorizacionListaEspera.ConsultaListaEspera, "roles", RolDireccion, false)]
    [InlineData(PoliticasAutorizacionListaEspera.ConsultaListaEspera, "roles", RolMiembroComite, false)]
    [InlineData(PoliticasAutorizacionListaEspera.ConsultaListaEspera, "roles", RolAdminFinanciero, false)]
    [InlineData(PoliticasAutorizacionListaEspera.ConsultaListaEspera, "scope", PoliticasAutorizacionListaEspera.ScopeEscrituraInterna, false)]
    [InlineData(PoliticasAutorizacionListaEspera.GestionListaEspera, "permissions", PermisoConsolidarEvaluaciones, true)]
    [InlineData(PoliticasAutorizacionListaEspera.GestionListaEspera, "permissions", PermisoLeerResultados, false)]
    [InlineData(PoliticasAutorizacionListaEspera.GestionListaEspera, "roles", RolCoordinador, false)]
    [InlineData(PoliticasAutorizacionListaEspera.GestionListaEspera, "roles", RolDireccion, false)]
    [InlineData(PoliticasAutorizacionListaEspera.GestionListaEspera, "roles", RolMiembroComite, false)]
    [InlineData(PoliticasAutorizacionListaEspera.GestionListaEspera, "roles", RolAdminFinanciero, false)]
    [InlineData(PoliticasAutorizacionListaEspera.GestionListaEspera, "scope", PoliticasAutorizacionListaEspera.ScopeEscrituraInterna, false)]
    [InlineData(PoliticasAutorizacionListaEspera.RegistroVacanteListaEsperaInterna, "roles", RolCoordinador, true)]
    [InlineData(PoliticasAutorizacionListaEspera.RegistroVacanteListaEsperaInterna, "scope", "openid postulaciones.internal.write profile", true)]
    [InlineData(PoliticasAutorizacionListaEspera.RegistroVacanteListaEsperaInterna, "scp", PoliticasAutorizacionListaEspera.ScopeEscrituraInterna, true)]
    [InlineData(PoliticasAutorizacionListaEspera.RegistroVacanteListaEsperaInterna, "permissions", PoliticasAutorizacionListaEspera.PermisoEscrituraInterna, true)]
    [InlineData(PoliticasAutorizacionListaEspera.RegistroVacanteListaEsperaInterna, "roles", RolDireccion, false)]
    [InlineData(PoliticasAutorizacionListaEspera.RegistroVacanteListaEsperaInterna, "roles", RolMiembroComite, false)]
    [InlineData(PoliticasAutorizacionListaEspera.RegistroVacanteListaEsperaInterna, "roles", RolAdminFinanciero, false)]
    [InlineData(PoliticasAutorizacionListaEspera.RegistroVacanteListaEsperaInterna, "scope", PoliticasAutorizacionConsolidacion.ScopeLecturaInterna, false)]
    public async Task PoliticasListaEspera_EvaluadasPorCredencial_AplicanMatrizAutorizacionEsperada(
        string nombrePolitica,
        string tipoClaim,
        string valorClaim,
        bool autorizadoEsperado)
    {
        // Arrange
        using var scope = _fabricaBase.Services.CreateScope();
        var proveedorPoliticas = scope.ServiceProvider.GetRequiredService<IAuthorizationPolicyProvider>();
        var servicioAutorizacion = scope.ServiceProvider.GetRequiredService<IAuthorizationService>();
        var politica = await proveedorPoliticas.GetPolicyAsync(nombrePolitica);
        var principal = CrearPrincipalConClaim(tipoClaim, valorClaim);

        // Act
        var resultado = await servicioAutorizacion.AuthorizeAsync(principal, resource: null, politica!);

        // Assert
        politica.Should().NotBeNull();
        resultado.Succeeded.Should().Be(autorizadoEsperado);
    }

    // HU 10.2 y HU 37.1 (RF-10 / PBAC): Coordinador con permisos PBAC y rol interno accede con 200 a los 6 endpoints públicos e internos.
    [Fact]
    public async Task EndpointsListaEsperaHttp_ConPermisosPbacYRolInterno_PermitenAccesoEnLosSeisEndpoints()
    {
        // Arrange
        var (convocatoriaId, entrada1Id, fabrica) = CrearFabricaConEscenarioActivo();
        using var fabricaActiva = fabrica;
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabricaActiva,
            UuidV7.Nuevo(),
            roles: [RolCoordinador],
            permisos: [PermisoLeerResultados, PermisoConsolidarEvaluaciones]);

        // Act
        var respLista = await cliente.GetAsync($"/api/v1/lista-espera/convocatorias/{convocatoriaId}");
        var respSiguiente = await cliente.GetAsync($"/api/v1/lista-espera/convocatorias/{convocatoriaId}/siguiente");
        var respVacantePublica = await cliente.PostAsync($"/api/v1/lista-espera/convocatorias/{convocatoriaId}/vacantes-liberadas", null);
        var respVacanteInterna = await cliente.PostAsync($"/internal/v1/lista-espera/convocatorias/{convocatoriaId}/vacantes-liberadas", null);
        var respPromoverPorId = await cliente.PostAsync($"/api/v1/lista-espera/convocatorias/{convocatoriaId}/entradas/{entrada1Id}/promover", null);
        var respPromoverSiguiente = await cliente.PostAsync($"/api/v1/lista-espera/convocatorias/{convocatoriaId}/promover-siguiente", null);

        // Assert
        respLista.StatusCode.Should().Be(HttpStatusCode.OK);
        respSiguiente.StatusCode.Should().Be(HttpStatusCode.OK);
        respVacantePublica.StatusCode.Should().Be(HttpStatusCode.OK);
        respVacanteInterna.StatusCode.Should().Be(HttpStatusCode.OK);
        respPromoverPorId.StatusCode.Should().Be(HttpStatusCode.OK);
        respPromoverSiguiente.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // HU 37.1 (RF-10 / OCP): Roles personalizados con evaluaciones:leer_resultados o evaluaciones:consolidar acceden a los endpoints públicos de lista de espera.
    [Fact]
    public async Task EndpointsListaEsperaHttp_ConRolPersonalizadoOcpYPermisosPbac_PermitenConsultasYMutacionesPublicas()
    {
        // Arrange
        var (convocatoriaId, entrada1Id, fabrica) = CrearFabricaConEscenarioActivo();
        using var fabricaActiva = fabrica;
        using var clienteLecturaOcp = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabricaActiva,
            UuidV7.Nuevo(),
            roles: [RolPersonalizadoOcp],
            permisos: [PermisoLeerResultados]);
        using var clienteGestionOcp = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabricaActiva,
            UuidV7.Nuevo(),
            roles: [RolPersonalizadoOcp],
            permisos: [PermisoConsolidarEvaluaciones]);

        // Act
        var respLista = await clienteLecturaOcp.GetAsync($"/api/v1/lista-espera/convocatorias/{convocatoriaId}");
        var respSiguiente = await clienteLecturaOcp.GetAsync($"/api/v1/lista-espera/convocatorias/{convocatoriaId}/siguiente");
        var respVacantePublica = await clienteGestionOcp.PostAsync($"/api/v1/lista-espera/convocatorias/{convocatoriaId}/vacantes-liberadas", null);
        var respPromoverPorId = await clienteGestionOcp.PostAsync($"/api/v1/lista-espera/convocatorias/{convocatoriaId}/entradas/{entrada1Id}/promover", null);
        var respPromoverSiguiente = await clienteGestionOcp.PostAsync($"/api/v1/lista-espera/convocatorias/{convocatoriaId}/promover-siguiente", null);

        // Assert
        respLista.StatusCode.Should().Be(HttpStatusCode.OK);
        respSiguiente.StatusCode.Should().Be(HttpStatusCode.OK);
        respVacantePublica.StatusCode.Should().Be(HttpStatusCode.OK);
        respPromoverPorId.StatusCode.Should().Be(HttpStatusCode.OK);
        respPromoverSiguiente.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // HU 10.2 y HU 37.1 (RF-10 / PBAC): Usuario con solo evaluaciones:leer_resultados consulta lista de espera (200) y recibe 403 en mutaciones públicas e internas.
    [Fact]
    public async Task EndpointsListaEsperaHttp_ConSoloPermisoLeerResultados_PermitenLecturasYDenieganMutacionesCon403()
    {
        // Arrange
        var (convocatoriaId, entrada1Id, fabrica) = CrearFabricaConEscenarioActivo();
        using var fabricaActiva = fabrica;
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabricaActiva,
            UuidV7.Nuevo(),
            roles: [RolDireccion],
            permisos: [PermisoLeerResultados]);

        // Act
        var respLista = await cliente.GetAsync($"/api/v1/lista-espera/convocatorias/{convocatoriaId}");
        var respSiguiente = await cliente.GetAsync($"/api/v1/lista-espera/convocatorias/{convocatoriaId}/siguiente");
        var respVacantePublica = await cliente.PostAsync($"/api/v1/lista-espera/convocatorias/{convocatoriaId}/vacantes-liberadas", null);
        var respVacanteInterna = await cliente.PostAsync($"/internal/v1/lista-espera/convocatorias/{convocatoriaId}/vacantes-liberadas", null);
        var respPromoverPorId = await cliente.PostAsync($"/api/v1/lista-espera/convocatorias/{convocatoriaId}/entradas/{entrada1Id}/promover", null);
        var respPromoverSiguiente = await cliente.PostAsync($"/api/v1/lista-espera/convocatorias/{convocatoriaId}/promover-siguiente", null);

        // Assert
        respLista.StatusCode.Should().Be(HttpStatusCode.OK);
        respSiguiente.StatusCode.Should().Be(HttpStatusCode.OK);
        await VerificarPermisoDenegadoAsync(respVacantePublica);
        await VerificarPermisoDenegadoAsync(respVacanteInterna);
        await VerificarPermisoDenegadoAsync(respPromoverPorId);
        await VerificarPermisoDenegadoAsync(respPromoverSiguiente);
    }

    // HU 10.2 y HU 37.1 (RF-10 / PBAC): Roles legados sin permissions y permisos ajenos reciben 403 PERMISO_DENEGADO.
    [Theory]
    [InlineData(RolCoordinador, new string[0], "GET", "/api/v1/lista-espera/convocatorias/11111111-1111-7111-8111-111111111111")]
    [InlineData(RolCoordinador, new string[0], "GET", "/api/v1/lista-espera/convocatorias/11111111-1111-7111-8111-111111111111/siguiente")]
    [InlineData(RolCoordinador, new string[0], "POST", "/api/v1/lista-espera/convocatorias/11111111-1111-7111-8111-111111111111/vacantes-liberadas")]
    [InlineData(RolCoordinador, new string[0], "POST", "/api/v1/lista-espera/convocatorias/11111111-1111-7111-8111-111111111111/entradas/22222222-2222-7222-8222-222222222222/promover")]
    [InlineData(RolCoordinador, new string[0], "POST", "/api/v1/lista-espera/convocatorias/11111111-1111-7111-8111-111111111111/promover-siguiente")]
    [InlineData(RolDireccion, new string[0], "GET", "/api/v1/lista-espera/convocatorias/11111111-1111-7111-8111-111111111111")]
    [InlineData(RolDireccion, new string[0], "POST", "/api/v1/lista-espera/convocatorias/11111111-1111-7111-8111-111111111111/vacantes-liberadas")]
    [InlineData(RolMiembroComite, new[] { PermisoCalificarEvaluaciones }, "GET", "/api/v1/lista-espera/convocatorias/11111111-1111-7111-8111-111111111111")]
    [InlineData(RolMiembroComite, new[] { PermisoCalificarEvaluaciones }, "GET", "/api/v1/lista-espera/convocatorias/11111111-1111-7111-8111-111111111111/siguiente")]
    [InlineData(RolMiembroComite, new[] { PermisoCalificarEvaluaciones }, "POST", "/api/v1/lista-espera/convocatorias/11111111-1111-7111-8111-111111111111/vacantes-liberadas")]
    [InlineData(RolMiembroComite, new string[0], "POST", "/internal/v1/lista-espera/convocatorias/11111111-1111-7111-8111-111111111111/vacantes-liberadas")]
    [InlineData(RolMiembroComite, new[] { PermisoCalificarEvaluaciones }, "POST", "/api/v1/lista-espera/convocatorias/11111111-1111-7111-8111-111111111111/entradas/22222222-2222-7222-8222-222222222222/promover")]
    [InlineData(RolMiembroComite, new[] { PermisoCalificarEvaluaciones }, "POST", "/api/v1/lista-espera/convocatorias/11111111-1111-7111-8111-111111111111/promover-siguiente")]
    [InlineData(RolAdminFinanciero, new string[0], "GET", "/api/v1/lista-espera/convocatorias/11111111-1111-7111-8111-111111111111")]
    [InlineData(RolAdminFinanciero, new string[0], "GET", "/api/v1/lista-espera/convocatorias/11111111-1111-7111-8111-111111111111/siguiente")]
    [InlineData(RolAdminFinanciero, new string[0], "POST", "/api/v1/lista-espera/convocatorias/11111111-1111-7111-8111-111111111111/vacantes-liberadas")]
    [InlineData(RolAdminFinanciero, new string[0], "POST", "/internal/v1/lista-espera/convocatorias/11111111-1111-7111-8111-111111111111/vacantes-liberadas")]
    [InlineData(RolAdminFinanciero, new string[0], "POST", "/api/v1/lista-espera/convocatorias/11111111-1111-7111-8111-111111111111/entradas/22222222-2222-7222-8222-222222222222/promover")]
    [InlineData(RolAdminFinanciero, new string[0], "POST", "/api/v1/lista-espera/convocatorias/11111111-1111-7111-8111-111111111111/promover-siguiente")]
    public async Task EndpointsListaEsperaHttp_SinPermisoRequerido_Retornan403PermisoDenegado(
        string rol,
        string[] permisos,
        string metodo,
        string ruta)
    {
        // Arrange
        using var cliente = CrearClientePruebaAutorizacion(rol, permisos);

        // Act
        var respuesta = await EnviarSolicitudAsync(cliente, metodo, ruta);

        // Assert
        await VerificarPermisoDenegadoAsync(respuesta);
    }

    // HU 10.2 (RF-10 / DEC-08): Service Token de escritura interna accede al endpoint interno (200) y recibe 403 en endpoints públicos.
    [Theory]
    [InlineData("scope", PoliticasAutorizacionListaEspera.ScopeEscrituraInterna)]
    [InlineData("scp", PoliticasAutorizacionListaEspera.ScopeEscrituraInterna)]
    [InlineData("permissions", PoliticasAutorizacionListaEspera.PermisoEscrituraInterna)]
    public async Task EndpointsListaEsperaHttp_ConTokenServicioEscritura_AutorizaVacanteInternaYDeniegaPublicosCon403(
        string tipoClaim,
        string valorClaim)
    {
        // Arrange
        var (convocatoriaId, entrada1Id, fabrica) = CrearFabricaConEscenarioActivo();
        using var fabricaActiva = fabrica;
        using var cliente = CrearClienteServicio(fabricaActiva, tipoClaim, valorClaim);

        // Act
        var respInterna = await cliente.PostAsync($"/internal/v1/lista-espera/convocatorias/{convocatoriaId}/vacantes-liberadas", null);
        var respLista = await cliente.GetAsync($"/api/v1/lista-espera/convocatorias/{convocatoriaId}");
        var respSiguiente = await cliente.GetAsync($"/api/v1/lista-espera/convocatorias/{convocatoriaId}/siguiente");
        var respVacantePublica = await cliente.PostAsync($"/api/v1/lista-espera/convocatorias/{convocatoriaId}/vacantes-liberadas", null);
        var respPromoverPorId = await cliente.PostAsync($"/api/v1/lista-espera/convocatorias/{convocatoriaId}/entradas/{entrada1Id}/promover", null);
        var respPromoverSiguiente = await cliente.PostAsync($"/api/v1/lista-espera/convocatorias/{convocatoriaId}/promover-siguiente", null);

        // Assert
        respInterna.StatusCode.Should().Be(HttpStatusCode.OK);
        await VerificarPermisoDenegadoAsync(respLista);
        await VerificarPermisoDenegadoAsync(respSiguiente);
        await VerificarPermisoDenegadoAsync(respVacantePublica);
        await VerificarPermisoDenegadoAsync(respPromoverPorId);
        await VerificarPermisoDenegadoAsync(respPromoverSiguiente);
    }

    // HU 10.2 (RF-10 / DEC-08): Service Token de solo lectura interna recibe 403 PERMISO_DENEGADO al registrar vacante liberada interna.
    [Fact]
    public async Task RegistrarVacanteLiberadaInternaHttp_ConTokenSoloLectura_Retorna403PermisoDenegado()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        using var cliente = _fabricaBase.CrearClienteTokenServicio(
            scopes: [PoliticasAutorizacionConsolidacion.ScopeLecturaInterna]);

        // Act
        var respuesta = await cliente.PostAsync(
            $"/internal/v1/lista-espera/convocatorias/{convocatoriaId}/vacantes-liberadas",
            content: null);

        // Assert
        await VerificarPermisoDenegadoAsync(respuesta);
    }

    // HU 10.2 (RF-10 / RBAC): Sin token de autenticación los 6 endpoints de lista de espera retornan 401 Unauthorized.
    [Theory]
    [InlineData("GET", "/api/v1/lista-espera/convocatorias/11111111-1111-7111-8111-111111111111")]
    [InlineData("GET", "/api/v1/lista-espera/convocatorias/11111111-1111-7111-8111-111111111111/siguiente")]
    [InlineData("POST", "/api/v1/lista-espera/convocatorias/11111111-1111-7111-8111-111111111111/vacantes-liberadas")]
    [InlineData("POST", "/internal/v1/lista-espera/convocatorias/11111111-1111-7111-8111-111111111111/vacantes-liberadas")]
    [InlineData("POST", "/api/v1/lista-espera/convocatorias/11111111-1111-7111-8111-111111111111/entradas/22222222-2222-7222-8222-222222222222/promover")]
    [InlineData("POST", "/api/v1/lista-espera/convocatorias/11111111-1111-7111-8111-111111111111/promover-siguiente")]
    public async Task EndpointsListaEsperaHttp_SinTokenDeAutenticacion_Retornan401Unauthorized(
        string metodo,
        string ruta)
    {
        // Arrange
        using var cliente = _fabricaBase.CrearClienteAnonimo();

        // Act
        var respuesta = await EnviarSolicitudAsync(cliente, metodo, ruta);

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    private WebApplicationFactory<Program> CrearFabrica(
        IEntradaListaEsperaRepository? repoLista = null,
        IGestorConcurrenciaListaEspera? gestor = null,
        IResultadoConsolidadoRepository? repoResultados = null,
        IDisponibilidadRankingClient? disponibilidadClient = null)
    {
        return _fabricaBase.ConConfiguracion(
            servicios =>
            {
                PostulacionesWebApplicationFactory.ReemplazarServicio(
                    servicios,
                    repoLista ?? Substitute.For<IEntradaListaEsperaRepository>());
                PostulacionesWebApplicationFactory.ReemplazarServicio(
                    servicios,
                    gestor ?? Substitute.For<IGestorConcurrenciaListaEspera>());
                PostulacionesWebApplicationFactory.ReemplazarServicio(
                    servicios,
                    repoResultados ?? Substitute.For<IResultadoConsolidadoRepository>());
                PostulacionesWebApplicationFactory.ReemplazarServicio(
                    servicios,
                    disponibilidadClient ?? Substitute.For<IDisponibilidadRankingClient>());
            },
            new FakeTimeProvider(_fechaBaseUtc));
    }

    private (Guid ConvocatoriaId, Guid Entrada1Id, WebApplicationFactory<Program> Fabrica) CrearFabricaConEscenarioActivo()
    {
        var convocatoriaId = UuidV7.Nuevo();
        var programaId = UuidV7.Nuevo();
        var p1 = UuidV7.Nuevo();
        var p2 = UuidV7.Nuevo();
        var e1 = CrearEntrada(convocatoriaId, programaId, p1, 1, 1500.00m);
        var e2 = CrearEntrada(convocatoriaId, programaId, p2, 2, 1400.00m);

        var repoLista = Substitute.For<IEntradaListaEsperaRepository>();
        repoLista.ListarPorConvocatoriaAsync(convocatoriaId, null, Arg.Any<CancellationToken>())
            .Returns([e1, e2]);
        repoLista.ObtenerSiguientePendientePorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(e1);

        var repoResultados = Substitute.For<IResultadoConsolidadoRepository>();
        repoResultados.ObtenerPorPostulacionAsync(p1, Arg.Any<CancellationToken>())
            .Returns(CrearResultadoConfirmadoEnListaEspera(convocatoriaId, p1, 3, 1500.00m));
        repoResultados.ObtenerPorPostulacionAsync(p2, Arg.Any<CancellationToken>())
            .Returns(CrearResultadoConfirmadoEnListaEspera(convocatoriaId, p2, 4, 1400.00m));

        var disponibilidadClient = CrearStubDisponibilidad(
            convocatoriaId,
            programaId,
            cuposDisponibles: 3,
            presupuestoBruto: 10000.00m,
            renovaciones: 1000.00m);

        return (
            convocatoriaId,
            e1.Id,
            CrearFabrica(repoLista, CrearStubGestor(convocatoriaId, [e1, e2]), repoResultados, disponibilidadClient));
    }

    private static EntradaListaEspera CrearEntrada(
        Guid convocatoriaId,
        Guid programaBecaId,
        Guid postulacionId,
        int posicionOrden,
        decimal monto = 1500.00m)
        => EntradaListaEspera.Crear(
            convocatoriaId,
            programaBecaId,
            postulacionId,
            posicionOrden,
            monto,
            _fechaBaseUtc.AddHours(-5),
            UuidV7.Nuevo());

    private static ResultadoConsolidadoRanking CrearResultadoConfirmadoEnListaEspera(
        Guid convocatoriaId,
        Guid postulacionId,
        int posicionRanking,
        decimal monto)
    {
        var resultado = ResultadoConsolidadoRanking.Crear(
            new ResultadoCalculoConsolidacion(
                convocatoriaId: convocatoriaId,
                postulacionId: postulacionId,
                excepcionEvaluadorUnico: false,
                justificacionEvaluadorUnico: null,
                autorizadorExcepcionId: null,
                cantidadEvaluacionesValidas: 2,
                puntajeConsolidado: 85.00m,
                diferenciaEntreEvaluadores: 4.00m,
                umbralDiscrepanciaAplicado: 20.00m,
                alertaDiscrepancia: false),
            _fechaBaseUtc.AddHours(-6),
            UuidV7.Nuevo());

        resultado.ConfirmarRanking(
            posicionRanking,
            monto,
            ClasificacionRanking.ListaDeEspera,
            _fechaBaseUtc.AddHours(-5),
            UuidV7.Nuevo());

        return resultado;
    }

    private static IGestorConcurrenciaListaEspera CrearStubGestor(
        Guid convocatoriaId,
        IReadOnlyList<EntradaListaEspera> entradas)
    {
        var gestor = Substitute.For<IGestorConcurrenciaListaEspera>();
        ConfigurarGestorVacante(gestor, convocatoriaId, entradas);
        gestor.EjecutarConBloqueoConvocatoriaAsync(
                convocatoriaId,
                Arg.Any<Func<IReadOnlyList<EntradaListaEspera>, CancellationToken, Task<PromocionListaEsperaDto>>>(),
                Arg.Any<CancellationToken>())
            .Returns(llamada => llamada
                .ArgAt<Func<IReadOnlyList<EntradaListaEspera>, CancellationToken, Task<PromocionListaEsperaDto>>>(1)(
                    entradas,
                    llamada.ArgAt<CancellationToken>(2)));
        return gestor;
    }

    private static void ConfigurarGestorVacante(
        IGestorConcurrenciaListaEspera gestor,
        Guid convocatoriaId,
        IReadOnlyList<EntradaListaEspera> entradas)
    {
        gestor.EjecutarConBloqueoConvocatoriaAsync(
                convocatoriaId,
                Arg.Any<Func<IReadOnlyList<EntradaListaEspera>, CancellationToken, Task<EntradaListaEsperaDto>>>(),
                Arg.Any<CancellationToken>())
            .Returns(llamada => llamada
                .ArgAt<Func<IReadOnlyList<EntradaListaEspera>, CancellationToken, Task<EntradaListaEsperaDto>>>(1)(
                    entradas,
                    llamada.ArgAt<CancellationToken>(2)));
    }

    private static IDisponibilidadRankingClient CrearStubDisponibilidad(
        Guid convocatoriaId,
        Guid programaId,
        int cuposDisponibles,
        decimal presupuestoBruto,
        decimal renovaciones)
    {
        var client = Substitute.For<IDisponibilidadRankingClient>();
        client.ObtenerDisponibilidadPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(new DisponibilidadProgramaRanking(
                convocatoriaId,
                programaId,
                cuposAsignadosConvocatoria: 5,
                cuposDisponiblesPrograma: cuposDisponibles,
                presupuestoDisponibleBruto: presupuestoBruto,
                presupuestoComprometidoRenovaciones: renovaciones,
                moneda: "USD"));
        return client;
    }

    private static IDisponibilidadRankingClient CrearStubDisponibilidadPorEscenario(
        Guid convocatoriaId,
        Guid programaId,
        string escenario)
    {
        if (escenario == "MS_PRG_CAIDO")
        {
            var clientCaido = Substitute.For<IDisponibilidadRankingClient>();
            clientCaido
                .When(c => c.ObtenerDisponibilidadPorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>()))
                .Do(_ => throw new DependenciaNoDisponibleException("MS-PRG"));
            return clientCaido;
        }

        return escenario == "SIN_CUPO"
            ? CrearStubDisponibilidad(convocatoriaId, programaId, cuposDisponibles: 0, presupuestoBruto: 5000.00m, renovaciones: 0.00m)
            : CrearStubDisponibilidad(convocatoriaId, programaId, cuposDisponibles: 1, presupuestoBruto: 1000.00m, renovaciones: 0.00m);
    }

    private HttpClient CrearClientePruebaAutorizacion(string rol, string[] permisos)
        => permisos.Length == 0
            ? _fabricaBase.CrearClienteAutenticado(UuidV7.Nuevo(), rol)
            : _fabricaBase.CrearClienteConClaims(UuidV7.Nuevo(), roles: [rol], permisos: permisos);

    private static HttpClient CrearClienteServicio(
        WebApplicationFactory<Program> fabrica,
        string tipoClaim,
        string valorClaim)
        => tipoClaim switch
        {
            "scope" => PostulacionesWebApplicationFactory.CrearClienteTokenServicio(fabrica, scopes: [valorClaim]),
            "permissions" => PostulacionesWebApplicationFactory.CrearClienteTokenServicio(fabrica, permisos: [valorClaim]),
            _ => PostulacionesWebApplicationFactory.CrearClienteTokenServicio(
                fabrica,
                claimsAdicionales: [new KeyValuePair<string, string>(tipoClaim, valorClaim)])
        };

    private static ClaimsPrincipal CrearPrincipalConClaim(string tipoClaim, string valorClaim)
        => new(new ClaimsIdentity(
            [
                new Claim("sub", UuidV7.Nuevo().ToString()),
                new Claim(tipoClaim, valorClaim)
            ],
            authenticationType: PostulacionesWebApplicationFactory.EsquemaAutenticacionPrueba,
            nameType: "sub",
            roleType: "roles"));

    private static Task<HttpResponseMessage> EnviarSolicitudAsync(
        HttpClient cliente,
        string metodo,
        string ruta)
        => metodo == "GET"
            ? cliente.GetAsync(ruta)
            : cliente.PostAsync(ruta, content: null);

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
