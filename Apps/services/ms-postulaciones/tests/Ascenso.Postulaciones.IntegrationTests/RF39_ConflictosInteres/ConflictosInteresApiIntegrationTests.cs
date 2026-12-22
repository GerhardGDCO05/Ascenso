using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Ascenso.Postulaciones.Api.Seguridad;
using Ascenso.Postulaciones.Application.Asignaciones.DTOs;
using Ascenso.Postulaciones.Application.Auditoria.Eventos;
using Ascenso.Postulaciones.Application.Auditoria.Interfaces;
using Ascenso.Postulaciones.Application.ConflictosInteres.DTOs;
using Ascenso.Postulaciones.Application.ListaEspera.Interfaces;
using Ascenso.Postulaciones.Domain.Asignaciones.Agregados;
using Ascenso.Postulaciones.Domain.Comites.Agregados;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Consolidacion.Agregados;
using Ascenso.Postulaciones.Domain.Consolidacion.ObjetosValor;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Evaluaciones.Agregados;
using Ascenso.Postulaciones.Domain.Evaluaciones.ObjetosValor;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Rubricas.Agregados;
using Ascenso.Postulaciones.Domain.Rubricas.Entidades;
using Ascenso.Postulaciones.Infrastructure.Persistence.Repositorios;
using Ascenso.Postulaciones.IntegrationTests.Compartido;
using Ascenso.Postulaciones.IntegrationTests.Persistencia;
using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Ascenso.Postulaciones.IntegrationTests.RF39_ConflictosInteres;

// RF-39 (HU 39.1, HU 39.2 y HU 37.1): Integración HTTP de ConflictosInteresController — contratos 200/201/400/401/403/404/409/422, matriz PBAC, captura de ipOrigen sin exposición ni PII y cruces E2E con RF-06/RF-08/RF-09/RF-10.
[Collection(ColeccionPostgreSql.Nombre)]
public sealed class ConflictosInteresApiIntegrationTests : IClassFixture<PostulacionesWebApplicationFactory>
{
    private const string RolMiembroComite = PoliticasAutorizacionConflictosInteres.RolMiembroComite;
    private const string RolCoordinador = PoliticasAutorizacionConflictosInteres.RolCoordinadorPrograma;
    private const string RolDireccion = PoliticasAutorizacionConflictosInteres.RolDireccion;
    private const string RolPostulante = "POSTULANTE";
    private const string RolPersonalizadoOcp = "GESTOR_EVALUACION_CUSTOM";
    private const string PermisoCalificarEvaluaciones = PoliticasAutorizacionConflictosInteres.PermisoCalificarEvaluaciones;
    private const string PermisoGestionarComites = PoliticasAutorizacionConflictosInteres.PermisoGestionarComites;
    private const string PermisoGestionarConflictosInteres = PoliticasAutorizacionConflictosInteres.PermisoGestionarConflictosInteres;
    private const string PermisoAutorizarExcepcion = PoliticasAutorizacionAsignaciones.PermisoAutorizarExcepcion;
    private const string PermisoConsolidarEvaluaciones = PoliticasAutorizacionConsolidacion.PermisoConsolidarEvaluaciones;
    private const string PermisoRegistrarPropia = "evaluaciones:registrar_propia";

    private static readonly DateTimeOffset _fechaBaseUtc = new(2026, 11, 29, 15, 0, 0, TimeSpan.Zero);

    private static readonly JsonSerializerOptions _opcionesJson = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly PostulacionesWebApplicationFactory _fabricaBase;
    private readonly PostgreSqlFixture _fixture;

    public ConflictosInteresApiIntegrationTests(
        PostulacionesWebApplicationFactory fabricaBase,
        PostgreSqlFixture fixture)
    {
        _fabricaBase = fabricaBase;
        _fixture = fixture;
    }

    // HU 39.1, HU 39.2 y HU 37.1 (RF-39 / RN-POS-06 / PBAC): Las cuatro políticas aplican estrictamente los permisos PBAC y rechazan roles legados sin permissions o evaluaciones:registrar_propia.
    [Theory]
    [InlineData(PoliticasAutorizacionConflictosInteres.RegistroConflictoInteres, RolPersonalizadoOcp, new[] { PermisoCalificarEvaluaciones }, true)]
    [InlineData(PoliticasAutorizacionConflictosInteres.RegistroConflictoInteres, RolPersonalizadoOcp, new[] { PermisoGestionarComites }, true)]
    [InlineData(PoliticasAutorizacionConflictosInteres.RegistroConflictoInteres, RolDireccion, new[] { PermisoGestionarConflictosInteres }, false)]
    [InlineData(PoliticasAutorizacionConflictosInteres.RegistroConflictoInteres, RolPersonalizadoOcp, new[] { PermisoRegistrarPropia }, false)]
    [InlineData(PoliticasAutorizacionConflictosInteres.RegistroConflictoInteres, RolCoordinador, new string[0], false)]
    [InlineData(PoliticasAutorizacionConflictosInteres.RegistroConflictoInteres, RolMiembroComite, new string[0], false)]
    [InlineData(PoliticasAutorizacionConflictosInteres.RegistroConflictoInteres, RolPostulante, new string[0], false)]
    [InlineData(PoliticasAutorizacionConflictosInteres.ConsultaConflictosInteresPostulacion, RolPersonalizadoOcp, new[] { PermisoCalificarEvaluaciones }, true)]
    [InlineData(PoliticasAutorizacionConflictosInteres.ConsultaConflictosInteresPostulacion, RolPersonalizadoOcp, new[] { PermisoGestionarConflictosInteres }, true)]
    [InlineData(PoliticasAutorizacionConflictosInteres.ConsultaConflictosInteresPostulacion, RolCoordinador, new[] { PermisoGestionarComites }, false)]
    [InlineData(PoliticasAutorizacionConflictosInteres.ConsultaConflictosInteresPostulacion, RolPersonalizadoOcp, new[] { PermisoRegistrarPropia }, false)]
    [InlineData(PoliticasAutorizacionConflictosInteres.ConsultaConflictosInteresPostulacion, RolCoordinador, new string[0], false)]
    [InlineData(PoliticasAutorizacionConflictosInteres.ConsultaConflictosInteresPostulacion, RolDireccion, new string[0], false)]
    [InlineData(PoliticasAutorizacionConflictosInteres.ConsultaConflictosInteresPostulacion, RolPostulante, new string[0], false)]
    [InlineData(PoliticasAutorizacionConflictosInteres.ListadoAlertasConflictosInteres, RolPersonalizadoOcp, new[] { PermisoGestionarConflictosInteres }, true)]
    [InlineData(PoliticasAutorizacionConflictosInteres.ListadoAlertasConflictosInteres, RolMiembroComite, new[] { PermisoCalificarEvaluaciones }, false)]
    [InlineData(PoliticasAutorizacionConflictosInteres.ListadoAlertasConflictosInteres, RolCoordinador, new string[0], false)]
    [InlineData(PoliticasAutorizacionConflictosInteres.ListadoAlertasConflictosInteres, RolDireccion, new string[0], false)]
    [InlineData(PoliticasAutorizacionConflictosInteres.ListadoAlertasConflictosInteres, RolPostulante, new string[0], false)]
    [InlineData(PoliticasAutorizacionConflictosInteres.GestionDelegacionConflictoInteres, RolPersonalizadoOcp, new[] { PermisoGestionarConflictosInteres }, true)]
    [InlineData(PoliticasAutorizacionConflictosInteres.GestionDelegacionConflictoInteres, RolMiembroComite, new[] { PermisoCalificarEvaluaciones }, false)]
    [InlineData(PoliticasAutorizacionConflictosInteres.GestionDelegacionConflictoInteres, RolCoordinador, new string[0], false)]
    [InlineData(PoliticasAutorizacionConflictosInteres.GestionDelegacionConflictoInteres, RolDireccion, new string[0], false)]
    [InlineData(PoliticasAutorizacionConflictosInteres.GestionDelegacionConflictoInteres, RolPostulante, new string[0], false)]
    public async Task PoliticasAutorizacion_EvaluadasPorPermisosPbac_PermitenSoloLosPermisosContractuales(
        string nombrePolitica,
        string rol,
        string[] permisos,
        bool debeAutorizar)
    {
        // Arrange
        using var scope = _fabricaBase.Services.CreateScope();
        var proveedorPoliticas = scope.ServiceProvider.GetRequiredService<IAuthorizationPolicyProvider>();
        var servicioAutorizacion = scope.ServiceProvider.GetRequiredService<IAuthorizationService>();
        var politica = await proveedorPoliticas.GetPolicyAsync(nombrePolitica);
        var principal = CrearPrincipal(rol, permisos);

        // Act
        var resultado = await servicioAutorizacion.AuthorizeAsync(principal, resource: null, politica!);

        // Assert
        politica.Should().NotBeNull();
        resultado.Succeeded.Should().Be(debeAutorizar);
    }

    // HU 39.1 y HU 39.2 (RF-39 / RN-POS-06): ManejadorResultadoAutorizacionRubricas traduce la denegación de las 4 políticas a 403 PERMISO_DENEGADO.
    [Theory]
    [InlineData(PoliticasAutorizacionConflictosInteres.RegistroConflictoInteres)]
    [InlineData(PoliticasAutorizacionConflictosInteres.ConsultaConflictosInteresPostulacion)]
    [InlineData(PoliticasAutorizacionConflictosInteres.ListadoAlertasConflictosInteres)]
    [InlineData(PoliticasAutorizacionConflictosInteres.GestionDelegacionConflictoInteres)]
    public async Task ManejadorAutorizacion_AntePoliticaDeConflictosDenegada_Retorna403PermisoDenegado(
        string nombrePolitica)
    {
        // Arrange
        var manejador = new ManejadorResultadoAutorizacionRubricas();
        var contexto = new DefaultHttpContext();
        contexto.Request.Path = "/api/v1/conflictos-interes";
        contexto.Response.Body = new MemoryStream();
        contexto.SetEndpoint(new Endpoint(
            _ => Task.CompletedTask,
            new EndpointMetadataCollection(new AuthorizeAttribute(nombrePolitica)),
            "EndpointConflictosPrueba"));
        var politica = new AuthorizationPolicyBuilder()
            .RequireRole(RolCoordinador)
            .Build();

        // Act
        await manejador.HandleAsync(
            _ => Task.CompletedTask,
            contexto,
            politica,
            PolicyAuthorizationResult.Forbid());

        // Assert
        contexto.Response.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
        contexto.Response.Body.Seek(0, SeekOrigin.Begin);
        using var documento = await JsonDocument.ParseAsync(contexto.Response.Body);
        documento.RootElement.GetProperty("codigo").GetString()
            .Should().Be(ManejadorResultadoAutorizacionRubricas.CodigoPermisoDenegado);
    }

    // HU 39.1 y HU 39.2 (RF-39 / RN-POS-06): Los cuatro endpoints rechazan solicitudes anónimas con 401 Unauthorized.
    [Theory]
    [InlineData("Registrar")]
    [InlineData("ObtenerPorPostulacion")]
    [InlineData("Listar")]
    [InlineData("AsignarDelegado")]
    public async Task EndpointsConflictosInteres_SinTokenAutenticacion_Retornan401(string operacion)
    {
        // Arrange
        using var cliente = _fabricaBase.CrearClienteAnonimo();

        // Act
        var respuesta = await EnviarSolicitudEndpointAsync(cliente, operacion, UuidV7.Nuevo(), UuidV7.Nuevo());

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    // HU 39.1, HU 39.2 y HU 37.1 (RF-39 / RN-POS-06 / PBAC): Roles legados sin permissions, DIRECCION con solo conflictos_interes:gestionar en POST y evaluaciones:registrar_propia reciben 403 PERMISO_DENEGADO.
    [Theory]
    [InlineData("Registrar", RolDireccion, new[] { PermisoGestionarConflictosInteres })]
    [InlineData("Registrar", RolCoordinador, new string[0])]
    [InlineData("Registrar", RolMiembroComite, new string[0])]
    [InlineData("Registrar", RolPersonalizadoOcp, new[] { PermisoRegistrarPropia })]
    [InlineData("Registrar", RolPostulante, new string[0])]
    [InlineData("ObtenerPorPostulacion", RolCoordinador, new string[0])]
    [InlineData("ObtenerPorPostulacion", RolMiembroComite, new string[0])]
    [InlineData("ObtenerPorPostulacion", RolDireccion, new string[0])]
    [InlineData("ObtenerPorPostulacion", RolPersonalizadoOcp, new[] { PermisoRegistrarPropia })]
    [InlineData("ObtenerPorPostulacion", RolPostulante, new string[0])]
    [InlineData("Listar", RolMiembroComite, new[] { PermisoCalificarEvaluaciones })]
    [InlineData("Listar", RolCoordinador, new string[0])]
    [InlineData("Listar", RolDireccion, new string[0])]
    [InlineData("Listar", RolPostulante, new string[0])]
    [InlineData("AsignarDelegado", RolMiembroComite, new[] { PermisoCalificarEvaluaciones })]
    [InlineData("AsignarDelegado", RolCoordinador, new string[0])]
    [InlineData("AsignarDelegado", RolDireccion, new string[0])]
    [InlineData("AsignarDelegado", RolPostulante, new string[0])]
    public async Task EndpointsConflictosInteres_SinPermisoPbacRequerido_Retornan403PermisoDenegado(
        string operacion,
        string rol,
        string[] permisos)
    {
        // Arrange
        using var cliente = CrearClientePruebaAutorizacion(rol, permisos);

        // Act
        var respuesta = await EnviarSolicitudEndpointAsync(cliente, operacion, UuidV7.Nuevo(), UuidV7.Nuevo());

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        await VerificarCodigoErrorAsync(respuesta, ManejadorResultadoAutorizacionRubricas.CodigoPermisoDenegado);
    }

    // HU 37.1 (RF-39 / OCP): Roles personalizados con comites:gestionar y conflictos_interes:gestionar ejecutan el ciclo completo sin nombres de rol fijos.
    [Fact]
    public async Task EndpointsConflictosInteres_ConRolPersonalizadoOcpYPermisosPbac_PermitenDeclararConsultarListarYDelegar()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var declaranteOcpId = UuidV7.Nuevo();
        var gestorOcpId = UuidV7.Nuevo();
        var delegadoId = UuidV7.Nuevo();
        var evaluadorA = UuidV7.Nuevo();

        await SembrarComiteYAsignacionesAsync(
            convocatoriaId,
            postulacionId,
            declaranteOcpId,
            [evaluadorA],
            [evaluadorA],
            _fechaBaseUtc);

        using var fabrica = CrearFabricaPostgreSql(_fechaBaseUtc.AddMinutes(10));
        using var clienteDeclaranteOcp = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            declaranteOcpId,
            roles: [RolPersonalizadoOcp],
            permisos: [PermisoGestionarComites]);
        using var clienteGestorOcp = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            gestorOcpId,
            roles: [RolPersonalizadoOcp],
            permisos: [PermisoGestionarConflictosInteres]);

        // Act
        var respRegistrar = await clienteDeclaranteOcp.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes",
            new { motivoJustificado = "Declaración emitida por rol personalizado OCP con comites:gestionar." });
        var conflictoCreado = (await respRegistrar.Content.ReadFromJsonAsync<ConflictoInteresDto>(_opcionesJson))!;
        var respConsultar = await clienteGestorOcp.GetAsync($"/api/v1/postulaciones/{postulacionId}/conflictos-interes");
        var respListar = await clienteGestorOcp.GetAsync($"/api/v1/conflictos-interes?convocatoriaId={convocatoriaId}");
        var respDelegar = await clienteGestorOcp.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes/{conflictoCreado.Id}/delegacion",
            new { usuarioDelegadoId = delegadoId, tipoDelegado = "DIRECCION" });

        // Assert
        respRegistrar.StatusCode.Should().Be(HttpStatusCode.Created);
        conflictoCreado.RolDeclarante.Should().Be("COORDINADOR");
        respConsultar.StatusCode.Should().Be(HttpStatusCode.OK);
        respListar.StatusCode.Should().Be(HttpStatusCode.OK);
        respDelegar.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // HU 39.1 (RF-39): Registrar conflicto rechaza cuerpo null, motivo inválido y rolDeclarante fuera de enum con 400 VALIDACION_FALLIDA.
    [Theory]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("{\"motivoJustificado\":\"\"}")]
    [InlineData("{\"motivoJustificado\":\"   \"}")]
    [InlineData("{\"motivoJustificado\":\"   corto   \"}")]
    [InlineData("{\"motivoJustificado\":\"Motivo suficientemente largo válido.\",\"rolDeclarante\":\"ROL_INVALIDO\"}")]
    public async Task RegistrarConflictoHttp_ConCuerpoNuloOMotivoORolDeclaranteInvalido_Retorna400ValidacionFallida(
        string cuerpoJson)
    {
        // Arrange
        var postulacionId = UuidV7.Nuevo();
        using var cliente = _fabricaBase.CrearClienteConClaims(
            UuidV7.Nuevo(),
            roles: [RolCoordinador],
            permisos: [PermisoGestionarComites]);
        using var contenido = new StringContent(cuerpoJson, Encoding.UTF8, "application/json");

        // Act
        var respuesta = await cliente.PostAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes",
            contenido);

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        await VerificarCodigoErrorAsync(respuesta, "VALIDACION_FALLIDA");
    }

    // HU 39.2 (RF-39): Listar alertas rechaza convocatoriaId vacío, estadoSeguimiento inválido y paginación fuera de rango con 400 VALIDACION_FALLIDA.
    [Theory]
    [InlineData("?convocatoriaId=00000000-0000-0000-0000-000000000000")]
    [InlineData("?estadoSeguimiento=ESTADO_INVALIDO")]
    [InlineData("?pagina=0")]
    [InlineData("?tamano=101")]
    public async Task ListarConflictosHttp_ConParametrosDeConsultaInvalidos_Retorna400ValidacionFallida(
        string queryString)
    {
        // Arrange
        using var cliente = _fabricaBase.CrearClienteConClaims(
            UuidV7.Nuevo(),
            roles: [RolCoordinador],
            permisos: [PermisoGestionarConflictosInteres]);

        // Act
        var respuesta = await cliente.GetAsync($"/api/v1/conflictos-interes{queryString}");

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        await VerificarCodigoErrorAsync(respuesta, "VALIDACION_FALLIDA");
    }

    // HU 39.2 (RF-39): Asignar delegado rechaza cuerpo null, tipoDelegado ausente/null/vacío y tipoDelegado fuera de enum con 400 VALIDACION_FALLIDA.
    [Theory]
    [InlineData("null")]
    [InlineData("{\"usuarioDelegadoId\":\"01950000-0000-7000-8000-000000000001\"}")]
    [InlineData("{\"usuarioDelegadoId\":\"01950000-0000-7000-8000-000000000001\",\"tipoDelegado\":null}")]
    [InlineData("{\"usuarioDelegadoId\":\"01950000-0000-7000-8000-000000000001\",\"tipoDelegado\":\"   \"}")]
    [InlineData("{\"usuarioDelegadoId\":\"01950000-0000-7000-8000-000000000001\",\"tipoDelegado\":\"GERENCIA\"}")]
    public async Task AsignarDelegadoHttp_ConCuerpoNuloOTipoDelegadoAusenteOInvalido_Retorna400ValidacionFallida(
        string cuerpoJson)
    {
        // Arrange
        var postulacionId = UuidV7.Nuevo();
        var conflictoId = UuidV7.Nuevo();
        using var cliente = _fabricaBase.CrearClienteConClaims(
            UuidV7.Nuevo(),
            roles: [RolDireccion],
            permisos: [PermisoGestionarConflictosInteres]);
        using var contenido = new StringContent(cuerpoJson, Encoding.UTF8, "application/json");

        // Act
        var respuesta = await cliente.PostAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes/{conflictoId}/delegacion",
            contenido);

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        await VerificarCodigoErrorAsync(respuesta, "VALIDACION_FALLIDA");
    }

    // HU 39.1 (RF-39 / RN-POS-06 / RN-PLT-05): Registra conflicto con 201 + Location, normaliza IPv4 mapeada en IPv6 desde servidor ignorando el body y no expone ipOrigen ni PII socioeconómica.
    [Fact]
    public async Task RegistrarConflictoHttp_ConIpV4MapeadaEnIpV6YBodyManipulado_PersisteIpNormalizadaSinExponerlaYRetorna201ConLocation()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();
        var evaluadorC = UuidV7.Nuevo();

        await SembrarComiteYAsignacionesAsync(
            convocatoriaId,
            postulacionId,
            coordinadorId,
            [evaluadorA, evaluadorB, evaluadorC],
            [evaluadorA, evaluadorB],
            _fechaBaseUtc);

        using var fabrica = CrearFabricaPostgreSql(_fechaBaseUtc.AddMinutes(10));
        using var clienteEvaluador = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            evaluadorA,
            roles: [RolMiembroComite],
            permisos: [PermisoCalificarEvaluaciones],
            ipRemota: "::ffff:203.0.113.7");

        // Act
        var respuesta = await clienteEvaluador.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes",
            new
            {
                motivoJustificado = "Vínculo académico directo con el postulante.",
                rolDeclarante = "EVALUADOR",
                ipOrigen = "198.51.100.99"
            });
        var json = await respuesta.Content.ReadAsStringAsync();
        var dto = JsonSerializer.Deserialize<ConflictoInteresDto>(json, _opcionesJson);

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.Created);
        respuesta.Headers.Location.Should().NotBeNull();
        respuesta.Headers.Location!.ToString()
            .Should().Contain($"/api/v1/postulaciones/{postulacionId}/conflictos-interes");
        json.Should().NotContain("ipOrigen");
        json.Should().NotContain("203.0.113.7");
        json.Should().NotContain("198.51.100.99");
        json.Should().NotContain("cedula");
        json.Should().NotContain("ingresos");

        dto.Should().NotBeNull();
        dto!.RolDeclarante.Should().Be("EVALUADOR");
        dto.EstadoSeguimiento.Should().Be("REEMPLAZADO");
        dto.Irreversible.Should().BeTrue();
        dto.UsuarioDeclaranteId.Should().Be(evaluadorA);
        dto.ConvocatoriaId.Should().Be(convocatoriaId);
        dto.AsignacionReemplazoId.Should().NotBeNull();

        await using var contextoVerificar = _fixture.CrearContexto();
        var persistido = await new ConflictoInteresRepository(contextoVerificar).ObtenerPorIdAsync(dto.Id);
        persistido.Should().NotBeNull();
        persistido!.IpOrigen.Should().Be("203.0.113.7");
    }

    // HU 39.1 y HU 39.2 (RF-39 / RN-POS-06): Consulta por postulación filtra visibilidad por rol y listado paginado filtra por estado sin exponer ipOrigen.
    [Fact]
    public async Task ConsultarYListarConflictosHttp_PorEvaluadorYCoordinador_FiltraVisibilidadSinExponerIpOrigen()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();
        var evaluadorC = UuidV7.Nuevo();

        await SembrarComiteYAsignacionesAsync(
            convocatoriaId,
            postulacionId,
            coordinadorId,
            [evaluadorA, evaluadorB, evaluadorC],
            [evaluadorA, evaluadorB],
            _fechaBaseUtc);

        using var fabrica = CrearFabricaPostgreSql(_fechaBaseUtc.AddMinutes(10));
        using var clienteEvaluador = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            evaluadorA,
            roles: [RolMiembroComite],
            permisos: [PermisoCalificarEvaluaciones],
            ipRemota: "203.0.113.8");
        using var clienteCoordinador = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            coordinadorId,
            roles: [RolCoordinador],
            permisos: [PermisoGestionarComites, PermisoGestionarConflictosInteres]);

        var respEval = await clienteEvaluador.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes",
            new { motivoJustificado = "Relación académica directa del evaluador." });
        var respCoord = await clienteCoordinador.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes",
            new { motivoJustificado = "Parentesco familiar cercano con el candidato." });

        // Act
        var respConsultaEval = await clienteEvaluador.GetAsync($"/api/v1/postulaciones/{postulacionId}/conflictos-interes");
        var respConsultaCoord = await clienteCoordinador.GetAsync($"/api/v1/postulaciones/{postulacionId}/conflictos-interes");
        var respAlertas = await clienteCoordinador.GetAsync(
            $"/api/v1/conflictos-interes?convocatoriaId={convocatoriaId}&estadoSeguimiento=DELEGACION_PENDIENTE&pagina=1&tamano=10");

        var jsonEval = await respConsultaEval.Content.ReadAsStringAsync();
        var jsonCoord = await respConsultaCoord.Content.ReadAsStringAsync();
        var jsonAlertas = await respAlertas.Content.ReadAsStringAsync();

        // Assert
        respEval.StatusCode.Should().Be(HttpStatusCode.Created);
        respCoord.StatusCode.Should().Be(HttpStatusCode.Created);
        respConsultaEval.StatusCode.Should().Be(HttpStatusCode.OK);
        respConsultaCoord.StatusCode.Should().Be(HttpStatusCode.OK);
        respAlertas.StatusCode.Should().Be(HttpStatusCode.OK);

        jsonEval.Should().NotContain("ipOrigen").And.NotContain("203.0.113.8");
        jsonCoord.Should().NotContain("ipOrigen").And.NotContain("203.0.113.8");
        jsonAlertas.Should().NotContain("ipOrigen");

        var listaEval = JsonSerializer.Deserialize<List<ConflictoInteresDto>>(jsonEval, _opcionesJson)!;
        listaEval.Should().ContainSingle(c => c.UsuarioDeclaranteId == evaluadorA);

        var listaCoord = JsonSerializer.Deserialize<List<ConflictoInteresDto>>(jsonCoord, _opcionesJson)!;
        listaCoord.Should().HaveCount(2);

        var pagina = JsonSerializer.Deserialize<PaginaDto<ConflictoInteresDto>>(jsonAlertas, _opcionesJson)!;
        pagina.Total.Should().Be(1);
        pagina.Items.Should().ContainSingle(c => c.UsuarioDeclaranteId == coordinadorId);
    }

    // HU 39.2 (RF-39 / RN-POS-06): Delegación por DIRECCION retorna 200 sin exponer ipOrigen, audita IP del actor y conserva inmutable la IP del declarante.
    [Fact]
    public async Task AsignarDelegadoHttp_PorDireccionConIpRemota_Retorna200AuditaIpDelActorYPreservaIpDelDeclarante()
    {
        // Arrange (Spy de auditoría para verificar evento saliente con IP del actor)
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var evaluadorA = UuidV7.Nuevo();
        var direccionId = UuidV7.Nuevo();
        var delegadoId = UuidV7.Nuevo();

        await SembrarComiteYAsignacionesAsync(
            convocatoriaId,
            postulacionId,
            coordinadorId,
            [evaluadorA],
            [evaluadorA],
            _fechaBaseUtc);

        var auditoriaEspia = new PublicadorAuditoriaEspia();
        using var fabrica = CrearFabricaPostgreSql(_fechaBaseUtc.AddMinutes(10), publicadorAuditoria: auditoriaEspia);
        using var clienteCoord = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            coordinadorId,
            roles: [RolCoordinador],
            permisos: [PermisoGestionarComites],
            ipRemota: "203.0.113.8");
        using var clienteDireccion = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            direccionId,
            roles: [RolDireccion],
            permisos: [PermisoGestionarConflictosInteres],
            ipRemota: "::ffff:203.0.113.42");

        var respRegistro = await clienteCoord.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes",
            new { motivoJustificado = "Parentesco familiar cercano con el candidato." });
        var conflictoCoord = (await respRegistro.Content.ReadFromJsonAsync<ConflictoInteresDto>(_opcionesJson))!;

        // Act
        var respDelegacion = await clienteDireccion.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes/{conflictoCoord.Id}/delegacion",
            new { usuarioDelegadoId = delegadoId, tipoDelegado = "DIRECCION" });
        var jsonDelegacion = await respDelegacion.Content.ReadAsStringAsync();
        var dtoDelegado = JsonSerializer.Deserialize<ConflictoInteresDto>(jsonDelegacion, _opcionesJson)!;

        // Assert
        respDelegacion.StatusCode.Should().Be(HttpStatusCode.OK);
        jsonDelegacion.Should().NotContain("ipOrigen").And.NotContain("203.0.113.42");
        dtoDelegado.EstadoSeguimiento.Should().Be("DELEGADO");
        dtoDelegado.UsuarioReemplazoDelegadoId.Should().Be(delegadoId);
        dtoDelegado.TipoDelegado.Should().Be("DIRECCION");

        auditoriaEspia.EventosDelegacion.Should().ContainSingle();
        auditoriaEspia.EventosDelegacion[0].UsuarioActorId.Should().Be(direccionId);
        auditoriaEspia.EventosDelegacion[0].IpOrigen.Should().Be("203.0.113.42");

        await using var contextoVerificar = _fixture.CrearContexto();
        var persistido = await new ConflictoInteresRepository(contextoVerificar).ObtenerPorIdAsync(conflictoCoord.Id);
        persistido!.IpOrigen.Should().Be("203.0.113.8");
    }

    // HU 39.1 (RF-39): Miembro del comité que intenta declarar como COORDINADOR recibe 403 ROL_DECLARANTE_NO_AUTORIZADO.
    [Fact]
    public async Task RegistrarConflictoHttp_ConRolDeclaranteNoPoseido_Retorna403RolDeclaranteNoAutorizado()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var evaluadorA = UuidV7.Nuevo();

        await SembrarComiteYAsignacionesAsync(
            convocatoriaId,
            postulacionId,
            coordinadorId,
            [evaluadorA],
            [evaluadorA],
            _fechaBaseUtc);

        using var fabrica = CrearFabricaPostgreSql(_fechaBaseUtc.AddMinutes(10));
        using var clienteEval = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            evaluadorA,
            roles: [RolMiembroComite],
            permisos: [PermisoCalificarEvaluaciones]);

        // Act
        var respuesta = await clienteEval.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes",
            new { motivoJustificado = "Motivo válido con rol que el usuario no posee.", rolDeclarante = "COORDINADOR" });

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        await VerificarCodigoErrorAsync(respuesta, "ROL_DECLARANTE_NO_AUTORIZADO");
    }

    // HU 39.1 (RF-39): Usuario con ambos roles que omite rolDeclarante recibe 422 ROL_DECLARANTE_REQUERIDO.
    [Fact]
    public async Task RegistrarConflictoHttp_ConDobleRolSinEspecificarRolDeclarante_Retorna422RolDeclaranteRequerido()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var evaluadorA = UuidV7.Nuevo();

        await SembrarComiteYAsignacionesAsync(
            convocatoriaId,
            postulacionId,
            coordinadorId,
            [evaluadorA],
            [evaluadorA],
            _fechaBaseUtc);

        using var fabrica = CrearFabricaPostgreSql(_fechaBaseUtc.AddMinutes(10));
        using var clienteAmbosRoles = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            UuidV7.Nuevo(),
            roles: [RolMiembroComite, RolCoordinador],
            permisos: [PermisoCalificarEvaluaciones, PermisoGestionarComites]);

        // Act
        var respuesta = await clienteAmbosRoles.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes",
            new { motivoJustificado = "Motivo válido sin desambiguar el rol declarante." });

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await VerificarCodigoErrorAsync(respuesta, "ROL_DECLARANTE_REQUERIDO");
    }

    // HU 39.1 (RF-39): Declarar conflicto sobre una postulación sin contexto local retorna 404 POSTULACION_SIN_CONTEXTO_EVALUACION.
    [Fact]
    public async Task RegistrarConflictoHttp_SobrePostulacionSinContextoLocal_Retorna404PostulacionSinContextoEvaluacion()
    {
        // Arrange
        using var fabrica = CrearFabricaPostgreSql(_fechaBaseUtc.AddMinutes(10));
        using var clienteCoord = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            UuidV7.Nuevo(),
            roles: [RolCoordinador],
            permisos: [PermisoGestionarComites]);

        // Act
        var respuesta = await clienteCoord.PostAsJsonAsync(
            $"/api/v1/postulaciones/{UuidV7.Nuevo()}/conflictos-interes",
            new { motivoJustificado = "Postulación desconocida sin contexto en base local." });

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        await VerificarCodigoErrorAsync(respuesta, "POSTULACION_SIN_CONTEXTO_EVALUACION");
    }

    // HU 39.1 (RF-39): Evaluador sin asignación vigente sobre la postulación recibe 422 EVALUADOR_SIN_ASIGNACION_VIGENTE.
    [Fact]
    public async Task RegistrarConflictoHttp_EvaluadorSinAsignacionVigente_Retorna422EvaluadorSinAsignacionVigente()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var evaluadorAsignado = UuidV7.Nuevo();
        var evaluadorSinAsignacion = UuidV7.Nuevo();

        await SembrarComiteYAsignacionesAsync(
            convocatoriaId,
            postulacionId,
            coordinadorId,
            [evaluadorAsignado, evaluadorSinAsignacion],
            [evaluadorAsignado],
            _fechaBaseUtc);

        using var fabrica = CrearFabricaPostgreSql(_fechaBaseUtc.AddMinutes(10));
        using var clienteSinAsig = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            evaluadorSinAsignacion,
            roles: [RolMiembroComite],
            permisos: [PermisoCalificarEvaluaciones]);

        // Act
        var respuesta = await clienteSinAsig.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes",
            new { motivoJustificado = "Intento de declarar conflicto sin asignación vigente." });

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await VerificarCodigoErrorAsync(respuesta, "EVALUADOR_SIN_ASIGNACION_VIGENTE");
    }

    // HU 39.1 (RF-39 / RN-POS-06): Declaración duplicada del mismo usuario sobre la misma postulación retorna 409 CONFLICTO_INTERES_YA_DECLARADO.
    [Fact]
    public async Task RegistrarConflictoHttp_CuandoUsuarioYaDeclaroSobrePostulacion_Retorna409ConflictoInteresYaDeclarado()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var evaluadorA = UuidV7.Nuevo();

        await SembrarComiteYAsignacionesAsync(
            convocatoriaId,
            postulacionId,
            coordinadorId,
            [evaluadorA],
            [evaluadorA],
            _fechaBaseUtc);

        using var fabrica = CrearFabricaPostgreSql(_fechaBaseUtc.AddMinutes(10));
        using var clienteCoord = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            coordinadorId,
            roles: [RolCoordinador],
            permisos: [PermisoGestionarComites]);

        var respPrimero = await clienteCoord.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes",
            new { motivoJustificado = "Primera declaración válida del coordinador." });

        // Act
        var respDuplicado = await clienteCoord.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes",
            new { motivoJustificado = "Segunda declaración duplicada sobre la misma postulación." });

        // Assert
        respPrimero.StatusCode.Should().Be(HttpStatusCode.Created);
        respDuplicado.StatusCode.Should().Be(HttpStatusCode.Conflict);
        await VerificarCodigoErrorAsync(respDuplicado, "CONFLICTO_INTERES_YA_DECLARADO");
    }

    // HU 39.2 (RF-39): Delegar un conflicto inexistente retorna 404 CONFLICTO_INTERES_NO_ENCONTRADO.
    [Fact]
    public async Task AsignarDelegadoHttp_ConConflictoInexistente_Retorna404ConflictoInteresNoEncontrado()
    {
        // Arrange
        using var fabrica = CrearFabricaPostgreSql(_fechaBaseUtc.AddMinutes(10));
        using var clienteDireccion = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            UuidV7.Nuevo(),
            roles: [RolDireccion],
            permisos: [PermisoGestionarConflictosInteres]);

        // Act
        var respuesta = await clienteDireccion.PostAsJsonAsync(
            $"/api/v1/postulaciones/{UuidV7.Nuevo()}/conflictos-interes/{UuidV7.Nuevo()}/delegacion",
            new { usuarioDelegadoId = UuidV7.Nuevo(), tipoDelegado = "DIRECCION" });

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        await VerificarCodigoErrorAsync(respuesta, "CONFLICTO_INTERES_NO_ENCONTRADO");
    }

    // HU 39.2 (RF-39 / RN-POS-06): El coordinador declarante no puede delegar su propio conflicto y recibe 403 CONFLICTO_INTERES_DECISOR.
    [Fact]
    public async Task AsignarDelegadoHttp_CuandoDeclaranteIntentaAutodelegarse_Retorna403ConflictoInteresDecisor()
    {
        // Arrange
        var postulacionId = UuidV7.Nuevo();
        var coordinadorDeclarante = UuidV7.Nuevo();
        await SembrarComiteYAsignacionesAsync(
            UuidV7.Nuevo(),
            postulacionId,
            coordinadorDeclarante,
            [UuidV7.Nuevo()],
            [],
            _fechaBaseUtc);

        using var fabrica = CrearFabricaPostgreSql(_fechaBaseUtc.AddMinutes(10));
        using var clienteDeclarante = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            coordinadorDeclarante,
            roles: [RolCoordinador],
            permisos: [PermisoGestionarConflictosInteres]);

        // Sembrar asignación para dar contexto a la postulación
        var conflictoCoord = await SembrarConflictoCoordinadorAsync(postulacionId, coordinadorDeclarante, "203.0.113.90");

        // Act
        var respuesta = await clienteDeclarante.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes/{conflictoCoord.Id}/delegacion",
            new { usuarioDelegadoId = UuidV7.Nuevo(), tipoDelegado = "COORDINADOR" });

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        await VerificarCodigoErrorAsync(respuesta, "CONFLICTO_INTERES_DECISOR");
    }

    // HU 39.2 (RF-39 / RN-POS-06): Designar como delegado a un usuario con conflicto sobre la postulación retorna 422 DELEGADO_INVALIDO.
    [Fact]
    public async Task AsignarDelegadoHttp_CuandoDelegadoTieneConflictoEnPostulacion_Retorna422DelegadoInvalido()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var coordinadorDeclarante = UuidV7.Nuevo();
        var otroCoordinador = UuidV7.Nuevo();
        var evaluadorConConflicto = UuidV7.Nuevo();

        await SembrarComiteYAsignacionesAsync(
            convocatoriaId,
            postulacionId,
            coordinadorDeclarante,
            [evaluadorConConflicto],
            [evaluadorConConflicto],
            _fechaBaseUtc);

        using var fabrica = CrearFabricaPostgreSql(_fechaBaseUtc.AddMinutes(10));
        using var clienteEval = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            evaluadorConConflicto,
            roles: [RolMiembroComite],
            permisos: [PermisoCalificarEvaluaciones]);
        using var clienteDeclarante = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            coordinadorDeclarante,
            roles: [RolCoordinador],
            permisos: [PermisoGestionarComites]);
        using var clienteOtroCoord = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            otroCoordinador,
            roles: [RolCoordinador],
            permisos: [PermisoGestionarConflictosInteres]);

        await clienteEval.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes",
            new { motivoJustificado = "Conflicto previo del evaluador sobre la postulación." });
        var respCoord = await clienteDeclarante.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes",
            new { motivoJustificado = "Conflicto del coordinador que requiere delegación." });
        var conflictoCoord = (await respCoord.Content.ReadFromJsonAsync<ConflictoInteresDto>(_opcionesJson))!;

        // Act
        var respuesta = await clienteOtroCoord.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes/{conflictoCoord.Id}/delegacion",
            new { usuarioDelegadoId = evaluadorConConflicto, tipoDelegado = "COORDINADOR" });

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await VerificarCodigoErrorAsync(respuesta, "DELEGADO_INVALIDO");
    }

    // HU 39.2 (RF-39): Intentar delegar un conflicto de rol EVALUADOR retorna 422 CONFLICTO_NO_REQUIERE_DELEGACION.
    [Fact]
    public async Task AsignarDelegadoHttp_SobreConflictoDeEvaluador_Retorna422ConflictoNoRequiereDelegacion()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var evaluadorA = UuidV7.Nuevo();

        await SembrarComiteYAsignacionesAsync(
            convocatoriaId,
            postulacionId,
            coordinadorId,
            [evaluadorA],
            [evaluadorA],
            _fechaBaseUtc);

        using var fabrica = CrearFabricaPostgreSql(_fechaBaseUtc.AddMinutes(10));
        using var clienteEval = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            evaluadorA,
            roles: [RolMiembroComite],
            permisos: [PermisoCalificarEvaluaciones]);
        using var clienteCoord = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            coordinadorId,
            roles: [RolCoordinador],
            permisos: [PermisoGestionarConflictosInteres]);

        var respEval = await clienteEval.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes",
            new { motivoJustificado = "Conflicto de evaluador sin requerimiento de delegación." });
        var conflictoEval = (await respEval.Content.ReadFromJsonAsync<ConflictoInteresDto>(_opcionesJson))!;

        // Act
        var respuesta = await clienteCoord.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes/{conflictoEval.Id}/delegacion",
            new { usuarioDelegadoId = UuidV7.Nuevo(), tipoDelegado = "COORDINADOR" });

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await VerificarCodigoErrorAsync(respuesta, "CONFLICTO_NO_REQUIERE_DELEGACION");
    }

    // HU 39.2 (RF-39 / RN-POS-06): Segundo intento de delegación retorna 409 DELEGACION_YA_ASIGNADA preservando inmutables los datos originales.
    [Fact]
    public async Task AsignarDelegadoHttp_CuandoConflictoYaFueDelegado_Retorna409DelegacionYaAsignadaYPreservaInmutabilidad()
    {
        // Arrange
        var postulacionId = UuidV7.Nuevo();
        var coordinadorDeclarante = UuidV7.Nuevo();
        var otroCoordinador = UuidV7.Nuevo();
        var direccionId = UuidV7.Nuevo();
        var delegadoValido = UuidV7.Nuevo();
        var conflicto = await SembrarConflictoCoordinadorAsync(postulacionId, coordinadorDeclarante, "203.0.113.90");

        using var fabrica = CrearFabricaPostgreSql(_fechaBaseUtc.AddMinutes(10));
        using var clienteOtroCoord = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            otroCoordinador,
            roles: [RolCoordinador],
            permisos: [PermisoGestionarConflictosInteres]);
        using var clienteDireccion = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            direccionId,
            roles: [RolDireccion],
            permisos: [PermisoGestionarConflictosInteres]);

        var respPrimero = await clienteOtroCoord.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes/{conflicto.Id}/delegacion",
            new { usuarioDelegadoId = delegadoValido, tipoDelegado = "COORDINADOR" });

        // Act
        var respSegundo = await clienteDireccion.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes/{conflicto.Id}/delegacion",
            new { usuarioDelegadoId = UuidV7.Nuevo(), tipoDelegado = "DIRECCION" });

        // Assert
        respPrimero.StatusCode.Should().Be(HttpStatusCode.OK);
        respSegundo.StatusCode.Should().Be(HttpStatusCode.Conflict);
        await VerificarCodigoErrorAsync(respSegundo, "DELEGACION_YA_ASIGNADA");

        await using var contextoVerificar = _fixture.CrearContexto();
        var persistido = await new ConflictoInteresRepository(contextoVerificar).ObtenerPorIdAsync(conflicto.Id);
        persistido!.MotivoJustificado.Should().Be("Motivo original inmutable del coordinador declarante.");
        persistido.RolDeclarante.Should().Be(RolConflicto.Coordinador);
        persistido.FechaDeclaracion.Should().Be(conflicto.FechaDeclaracion);
        persistido.IpOrigen.Should().Be("203.0.113.90");
        persistido.UsuarioReemplazoDelegadoId.Should().Be(delegadoValido);
    }

    // HU 39.1 (RF-39 / RF-08 / RN-POS-06): Declarar conflicto con evaluación definitiva y suplente disponible invalida la evaluación conservando puntaje, crea reemplazo y revoca acceso a borrador y coevaluadores.
    [Fact]
    public async Task RegistrarConflictoHttp_ConEvaluacionDefinitivaYSuplenteDisponible_InvalidaEvaluacionReasignaYRevocaAccesoRf08()
    {
        // Arrange
        var programaId = UuidV7.Nuevo();
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();
        var evaluadorC = UuidV7.Nuevo();

        var (_, criterio, _, asignaciones) = await SembrarBaseEvaluacionAsync(
            programaId,
            convocatoriaId,
            postulacionId,
            coordinadorId,
            [evaluadorA, evaluadorB, evaluadorC],
            [evaluadorA, evaluadorB],
            _fechaBaseUtc);

        var asignacionA = asignaciones[evaluadorA];
        var fechaEnvioOriginal = _fechaBaseUtc.AddMinutes(30);
        var evaluacionA = await SembrarEvaluacionDefinitivaAsync(
            asignacionA.Id,
            criterio.RubricaEvaluacionId,
            criterio.Id,
            evaluadorA,
            puntaje: 80.00m,
            fechaEnvioOriginal);

        var instanteDeclaracion = _fechaBaseUtc.AddHours(1);
        using var fabrica = CrearFabricaPostgreSql(
            instanteDeclaracion,
            convocatoriaClient: CrearConvocatoriaClient(convocatoriaId, EstadoConvocatoriaExterna.Publicada, instanteDeclaracion));
        using var clienteA = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            evaluadorA,
            roles: [RolMiembroComite],
            permisos: [PermisoCalificarEvaluaciones],
            ipRemota: "203.0.113.50");

        // Act
        var respRegistro = await clienteA.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes",
            new { motivoJustificado = "Relación de tutoría académica reciente con el postulante." });
        var dto = await respRegistro.Content.ReadFromJsonAsync<ConflictoInteresDto>(_opcionesJson);

        var respBorrador = await clienteA.PutAsJsonAsync(
            $"/api/v1/evaluaciones/asignaciones/{asignacionA.Id}/borrador",
            new
            {
                comentariosGenerales = "Intento tras declarar conflicto.",
                calificaciones = new[] { new { criterioEvaluacionId = criterio.Id, puntajeAsignado = 85.00m, comentario = "ok" } }
            });
        var respCoevaluadores = await clienteA.GetAsync(
            $"/api/v1/evaluaciones/postulaciones/{postulacionId}/coevaluadores");

        // Assert
        respRegistro.StatusCode.Should().Be(HttpStatusCode.Created);
        dto.Should().NotBeNull();
        dto!.EstadoSeguimiento.Should().Be("REEMPLAZADO");
        dto.AsignacionReasignadaId.Should().Be(asignacionA.Id);
        dto.AsignacionReemplazoId.Should().NotBeNull();

        respBorrador.StatusCode.Should().Be(HttpStatusCode.Conflict);
        await VerificarCodigoErrorAsync(respBorrador, "EVALUACION_INVALIDADA");
        respCoevaluadores.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        await VerificarCodigoErrorAsync(respCoevaluadores, "EVALUACION_CONFIDENCIAL");

        await using var contextoVerificar = _fixture.CrearContexto();
        var asigReasignada = await contextoVerificar.AsignacionesEvaluacion.AsNoTracking().SingleAsync(a => a.Id == asignacionA.Id);
        asigReasignada.Estado.Should().Be(EstadoAsignacionEvaluacion.ReasignadaPorConflicto);

        var asigReemplazo = await contextoVerificar.AsignacionesEvaluacion.AsNoTracking().SingleAsync(a => a.Id == dto.AsignacionReemplazoId!.Value);
        asigReemplazo.UsuarioEvaluadorId.Should().Be(evaluadorC);
        asigReemplazo.Estado.Should().Be(EstadoAsignacionEvaluacion.Pendiente);
        asigReemplazo.FechaLimiteEvaluacion.Should().Be(asignacionA.FechaLimiteEvaluacion);

        var evalInvalidada = await contextoVerificar.Evaluaciones.AsNoTracking().SingleAsync(e => e.Id == evaluacionA.Id);
        evalInvalidada.Estado.Should().Be(EstadoEvaluacion.InvalidadaPorConflicto);
        evalInvalidada.PuntajeTotalPonderado.Should().Be(80.00m);
        evalInvalidada.FechaEnvio.Should().Be(fechaEnvioOriginal);
        evalInvalidada.MotivoInvalidacion.Should().NotBeNullOrWhiteSpace();
        evalInvalidada.Version.Should().BeGreaterThan(evaluacionA.Version);
    }

    // HU 39.1 (RF-39 / RF-08 / RN-POS-06): Tras declarar conflicto sin evaluación previa, la asignación reasignada rechaza borrador con 409 ASIGNACION_NO_EVALUABLE y coevaluadores con 403 EVALUACION_CONFIDENCIAL.
    [Fact]
    public async Task RegistrarConflictoHttp_SinEvaluacionPrevia_RevocaBorradorYCoevaluadoresRf08()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();
        var evaluadorC = UuidV7.Nuevo();

        var (_, criterio, _, asignaciones) = await SembrarBaseEvaluacionAsync(
            UuidV7.Nuevo(),
            convocatoriaId,
            postulacionId,
            coordinadorId,
            [evaluadorA, evaluadorB, evaluadorC],
            [evaluadorA, evaluadorB],
            _fechaBaseUtc);
        var asignacionA = asignaciones[evaluadorA];

        var instante = _fechaBaseUtc.AddMinutes(30);
        using var fabrica = CrearFabricaPostgreSql(
            instante,
            convocatoriaClient: CrearConvocatoriaClient(convocatoriaId, EstadoConvocatoriaExterna.Publicada, instante));
        using var clienteA = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            evaluadorA,
            roles: [RolMiembroComite],
            permisos: [PermisoCalificarEvaluaciones],
            ipRemota: "203.0.113.60");

        // Act
        var respRegistro = await clienteA.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes",
            new { motivoJustificado = "Relación académica incompatible con la evaluación imparcial." });
        var respBorrador = await clienteA.PutAsJsonAsync(
            $"/api/v1/evaluaciones/asignaciones/{asignacionA.Id}/borrador",
            new
            {
                calificaciones = new[]
                {
                    new
                    {
                        criterioEvaluacionId = criterio.Id,
                        puntajeAsignado = 75.00m,
                        comentario = "Intento de borrador tras declarar conflicto."
                    }
                },
                comentariosGenerales = "Intento posterior al conflicto."
            });
        var respCoevaluadores = await clienteA.GetAsync(
            $"/api/v1/evaluaciones/postulaciones/{postulacionId}/coevaluadores");

        // Assert
        respRegistro.StatusCode.Should().Be(HttpStatusCode.Created);
        respBorrador.StatusCode.Should().Be(HttpStatusCode.Conflict);
        await VerificarCodigoErrorAsync(respBorrador, "ASIGNACION_NO_EVALUABLE");
        respCoevaluadores.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        await VerificarCodigoErrorAsync(respCoevaluadores, "EVALUACION_CONFIDENCIAL");
    }

    // HU 39.1 (RF-39 / RN-POS-06): Sin suplentes elegibles en el comité persiste REEMPLAZO_PENDIENTE sin crear nueva asignación e invalida evaluación.
    [Fact]
    public async Task RegistrarConflictoHttp_SinSuplenteElegibleEnComite_PersisteReemplazoPendienteEInvalidaEvaluacion()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();

        var (_, criterio, _, asignaciones) = await SembrarBaseEvaluacionAsync(
            UuidV7.Nuevo(),
            convocatoriaId,
            postulacionId,
            coordinadorId,
            [evaluadorA, evaluadorB],
            [evaluadorA, evaluadorB],
            _fechaBaseUtc);

        var evaluacionA = await SembrarEvaluacionDefinitivaAsync(
            asignaciones[evaluadorA].Id,
            criterio.RubricaEvaluacionId,
            criterio.Id,
            evaluadorA,
            puntaje: 75.00m,
            _fechaBaseUtc.AddMinutes(15));

        using var fabrica = CrearFabricaPostgreSql(_fechaBaseUtc.AddMinutes(45));
        using var clienteA = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            evaluadorA,
            roles: [RolMiembroComite],
            permisos: [PermisoCalificarEvaluaciones]);

        // Act
        var respuesta = await clienteA.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes",
            new { motivoJustificado = "Conflicto sin suplentes disponibles en el comité." });
        var dto = await respuesta.Content.ReadFromJsonAsync<ConflictoInteresDto>(_opcionesJson);

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.Created);
        dto!.EstadoSeguimiento.Should().Be("REEMPLAZO_PENDIENTE");
        dto.AsignacionReemplazoId.Should().BeNull();

        await using var contextoVerificar = _fixture.CrearContexto();
        (await contextoVerificar.AsignacionesEvaluacion.CountAsync(a => a.PostulacionId == postulacionId)).Should().Be(2);
        var evalPers = await contextoVerificar.Evaluaciones.AsNoTracking().SingleAsync(e => e.Id == evaluacionA.Id);
        evalPers.Estado.Should().Be(EstadoEvaluacion.InvalidadaPorConflicto);
    }

    // HU 39.1 y HU 39.2 (RF-39 / RF-06): RF-06 excluye evaluador conflictuado (422) y al asignar nuevo miembro cierra REEMPLAZO_PENDIENTE atómicamente.
    [Fact]
    public async Task RegistrarConflictoHttp_ConAsignacionManualPosteriorEnRf06_ExcluyeConflictuadoYCierraReemplazoPendiente()
    {
        // Arrange
        var programaId = UuidV7.Nuevo();
        var convocatoriaId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();
        var evaluadorNuevoD = UuidV7.Nuevo();

        Guid postulacionId;
        await using (var contextoPostulacion = _fixture.CrearContexto())
        {
            var postulacion = await SemillaPostulacionEvaluacionHelper.SembrarAsync(
                contextoPostulacion,
                convocatoriaId,
                programaId,
                EstadoPostulacion.EnEvaluacion,
                _fechaBaseUtc.AddHours(-4));
            postulacionId = postulacion.Id;
        }

        var (_, _, comite, _) = await SembrarBaseEvaluacionAsync(
            programaId,
            convocatoriaId,
            postulacionId,
            coordinadorId,
            [evaluadorA, evaluadorB],
            [evaluadorA, evaluadorB],
            _fechaBaseUtc);

        using var fabrica = CrearFabricaPostgreSql(_fechaBaseUtc.AddMinutes(15));
        using var clienteA = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            evaluadorA,
            roles: [RolMiembroComite],
            permisos: [PermisoCalificarEvaluaciones]);
        using var clienteCoord = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            coordinadorId,
            roles: [RolCoordinador],
            permisos: [PermisoGestionarComites]);

        var respConflicto = await clienteA.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes",
            new { motivoJustificado = "Conflicto sin reemplazo inmediato para cerrar vía RF-06." });
        var conflictoPendiente = (await respConflicto.Content.ReadFromJsonAsync<ConflictoInteresDto>(_opcionesJson))!;

        // Act
        var respAsignarConflictuado = await clienteCoord.PostAsJsonAsync(
            "/api/v1/asignaciones-evaluacion",
            new
            {
                comiteId = comite.Id,
                postulacionId,
                fechaLimiteEvaluacion = _fechaBaseUtc.AddDays(5),
                usuariosEvaluadoresIds = new[] { evaluadorA }
            });

        var respAgregarMiembro = await clienteCoord.PostAsJsonAsync(
            $"/api/v1/comites-evaluadores/{comite.Id}/miembros",
            new { usuarioEvaluadorId = evaluadorNuevoD, tipo = "EXTERNO" });
        var respAsignarNuevo = await clienteCoord.PostAsJsonAsync(
            "/api/v1/asignaciones-evaluacion",
            new
            {
                comiteId = comite.Id,
                postulacionId,
                fechaLimiteEvaluacion = _fechaBaseUtc.AddDays(5),
                usuariosEvaluadoresIds = new[] { evaluadorNuevoD }
            });
        var asignacionesCreadas = (await respAsignarNuevo.Content.ReadFromJsonAsync<AsignacionesPostulacionDto>(_opcionesJson))!;
        var nuevaAsignacionId = asignacionesCreadas.Asignaciones.Single().Id;

        // Assert
        conflictoPendiente.EstadoSeguimiento.Should().Be("REEMPLAZO_PENDIENTE");
        respAsignarConflictuado.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await VerificarCodigoErrorAsync(respAsignarConflictuado, "EVALUADOR_CON_CONFLICTO_INTERES");
        respAgregarMiembro.StatusCode.Should().Be(HttpStatusCode.Created);
        respAsignarNuevo.StatusCode.Should().Be(HttpStatusCode.Created);

        await using var contextoVerificar = _fixture.CrearContexto();
        var conflictoCerrado = await new ConflictoInteresRepository(contextoVerificar).ObtenerPorIdAsync(conflictoPendiente.Id);
        conflictoCerrado!.EstadoSeguimiento.Should().Be(EstadoSeguimientoConflictoInteres.Reemplazado);
        conflictoCerrado.AsignacionReemplazoId.Should().Be(nuevaAsignacionId);
    }

    // HU 39.1 (RF-39 / RF-09): Flujo S3 — al quedar menos de dos definitivas elimina el consolidado provisional y bloquea ConfirmarRanking con 422.
    [Fact]
    public async Task RegistrarConflictoHttp_ConConsolidadoProvisionalYMenosDeDosValidas_EliminaProvisionalYBloqueaConfirmarRankingRf09()
    {
        // Arrange
        var programaId = UuidV7.Nuevo();
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();

        var (_, criterio, _, asignaciones) = await SembrarBaseEvaluacionAsync(
            programaId,
            convocatoriaId,
            postulacionId,
            coordinadorId,
            [evaluadorA, evaluadorB],
            [evaluadorA, evaluadorB],
            _fechaBaseUtc);

        await SembrarEvaluacionDefinitivaAsync(asignaciones[evaluadorA].Id, criterio.RubricaEvaluacionId, criterio.Id, evaluadorA, 80.00m, _fechaBaseUtc.AddMinutes(10));
        await SembrarEvaluacionDefinitivaAsync(asignaciones[evaluadorB].Id, criterio.RubricaEvaluacionId, criterio.Id, evaluadorB, 90.00m, _fechaBaseUtc.AddMinutes(12));
        await SembrarResultadoConsolidadoProvisionalAsync(convocatoriaId, postulacionId, 85.00m, 2, _fechaBaseUtc.AddMinutes(20), coordinadorId);

        var instanteDeclaracion = _fechaBaseUtc.AddMinutes(30);
        using var fabrica = CrearFabricaPostgreSql(
            instanteDeclaracion,
            convocatoriaClient: CrearConvocatoriaClient(convocatoriaId, EstadoConvocatoriaExterna.Cerrada, instanteDeclaracion),
            disponibilidadClient: CrearDisponibilidadClient(convocatoriaId, programaId, cupos: 2, presupuesto: 5000.00m),
            proveedorMonto: CrearProveedorMonto(convocatoriaId, programaId, new Dictionary<Guid, decimal> { [postulacionId] = 1000.00m }),
            generadorListaEspera: Substitute.For<IGeneradorListaEsperaRanking>());

        using var clienteA = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            evaluadorA,
            roles: [RolMiembroComite],
            permisos: [PermisoCalificarEvaluaciones]);
        using var clienteCoord = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            coordinadorId,
            roles: [RolCoordinador],
            permisos: [PermisoConsolidarEvaluaciones]);

        // Act
        var respConflicto = await clienteA.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes",
            new { motivoJustificado = "Conflicto declarado cuando el ranking aún es provisional." });
        var respConfirmar = await clienteCoord.PostAsJsonAsync(
            $"/api/v1/rankings/convocatorias/{convocatoriaId}/confirmar",
            new { });

        // Assert
        respConflicto.StatusCode.Should().Be(HttpStatusCode.Created);
        respConfirmar.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        await using var contextoVerificar = _fixture.CrearContexto();
        var resultadoRestante = await new ResultadoConsolidadoRepository(contextoVerificar).ObtenerPorPostulacionAsync(postulacionId);
        resultadoRestante.Should().BeNull();
    }

    // HU 39.1 (RF-39 / RF-09): Con tres evaluaciones definitivas y consolidado provisional recalcula el puntaje excluyendo la invalidada.
    [Fact]
    public async Task RegistrarConflictoHttp_ConTresDefinitivasYProvisional_RecalculaConsolidadoSinEvaluacionInvalidadaRf09()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();
        var evaluadorC = UuidV7.Nuevo();

        var (_, criterio, _, asignaciones) = await SembrarBaseEvaluacionAsync(
            UuidV7.Nuevo(),
            convocatoriaId,
            postulacionId,
            coordinadorId,
            [evaluadorA, evaluadorB, evaluadorC],
            [evaluadorA, evaluadorB, evaluadorC],
            _fechaBaseUtc);

        await SembrarEvaluacionDefinitivaAsync(asignaciones[evaluadorA].Id, criterio.RubricaEvaluacionId, criterio.Id, evaluadorA, 60.00m, _fechaBaseUtc.AddMinutes(10));
        await SembrarEvaluacionDefinitivaAsync(asignaciones[evaluadorB].Id, criterio.RubricaEvaluacionId, criterio.Id, evaluadorB, 94.00m, _fechaBaseUtc.AddMinutes(11));
        await SembrarEvaluacionDefinitivaAsync(asignaciones[evaluadorC].Id, criterio.RubricaEvaluacionId, criterio.Id, evaluadorC, 86.00m, _fechaBaseUtc.AddMinutes(12));
        await SembrarResultadoConsolidadoProvisionalAsync(convocatoriaId, postulacionId, 80.00m, 3, _fechaBaseUtc.AddMinutes(20), coordinadorId);

        using var fabrica = CrearFabricaPostgreSql(_fechaBaseUtc.AddMinutes(30));
        using var clienteA = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            evaluadorA,
            roles: [RolMiembroComite],
            permisos: [PermisoCalificarEvaluaciones]);

        // Act
        var respConflicto = await clienteA.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes",
            new { motivoJustificado = "Conflicto con tres evaluadores para recalcular con dos válidas." });

        // Assert
        respConflicto.StatusCode.Should().Be(HttpStatusCode.Created);

        await using var contextoVerificar = _fixture.CrearContexto();
        var recalculado = await new ResultadoConsolidadoRepository(contextoVerificar).ObtenerPorPostulacionAsync(postulacionId);
        recalculado.Should().NotBeNull();
        recalculado!.CantidadEvaluacionesValidas.Should().Be(2);
        recalculado.PuntajeConsolidado.Should().Be(90.00m);
        recalculado.EstadoConfirmacionRanking.Should().Be(EstadoRanking.Provisional);
    }

    // HU 39.1 (RF-39 / RF-09): Declarar conflicto cuando el ranking ya fue confirmado retorna 409 CONSOLIDACION_CERRADA sin mutar datos.
    [Fact]
    public async Task RegistrarConflictoHttp_ConRankingYaConfirmado_Retorna409ConsolidacionCerradaSinMutarDatos()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();

        var (_, criterio, _, asignaciones) = await SembrarBaseEvaluacionAsync(
            UuidV7.Nuevo(),
            convocatoriaId,
            postulacionId,
            coordinadorId,
            [evaluadorA, evaluadorB],
            [evaluadorA],
            _fechaBaseUtc);
        var evaluacion = await SembrarEvaluacionDefinitivaAsync(
            asignaciones[evaluadorA].Id,
            criterio.RubricaEvaluacionId,
            criterio.Id,
            evaluadorA,
            85.00m,
            _fechaBaseUtc.AddMinutes(5));

        var resultadoConfirmado = CrearResultadoProvisional(convocatoriaId, postulacionId, 85.00m, 2, _fechaBaseUtc.AddMinutes(10), coordinadorId);
        resultadoConfirmado.ConfirmarRanking(1, 1000.00m, ClasificacionRanking.DentroDeCupo, _fechaBaseUtc.AddMinutes(15), coordinadorId);
        await using (var ctx = _fixture.CrearContexto())
        {
            ctx.ResultadosConsolidadosRanking.Add(resultadoConfirmado);
            await ctx.GuardarCambiosAsync();
        }

        using var fabrica = CrearFabricaPostgreSql(_fechaBaseUtc.AddMinutes(30));
        using var clienteA = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            evaluadorA,
            roles: [RolMiembroComite],
            permisos: [PermisoCalificarEvaluaciones]);

        // Act
        var respuesta = await clienteA.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes",
            new { motivoJustificado = "Intento de declarar conflicto sobre ranking ya confirmado." });

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        await VerificarCodigoErrorAsync(respuesta, "CONSOLIDACION_CERRADA");

        await using var ctxVerificar = _fixture.CrearContexto();
        (await ctxVerificar.ConflictosInteres.AnyAsync(c => c.PostulacionId == postulacionId)).Should().BeFalse();
        (await ctxVerificar.Evaluaciones.AsNoTracking().SingleAsync(e => e.Id == evaluacion.Id)).Estado.Should().Be(EstadoEvaluacion.EnviadaDefinitiva);
        (await ctxVerificar.AsignacionesEvaluacion.AsNoTracking().SingleAsync(a => a.Id == asignaciones[evaluadorA].Id)).Estado.Should().Be(EstadoAsignacionEvaluacion.Completada);
    }

    // HU 39.1 (RF-39 / RF-10): Declarar conflicto cuando existe decisión formal de caso límite retorna 409 CONSOLIDACION_CERRADA sin mutar datos.
    [Fact]
    public async Task RegistrarConflictoHttp_ConDecisionCasoLimiteRegistrada_Retorna409ConsolidacionCerradaSinMutarDatos()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();

        var (_, criterio, _, asignaciones) = await SembrarBaseEvaluacionAsync(
            UuidV7.Nuevo(),
            convocatoriaId,
            postulacionId,
            coordinadorId,
            [evaluadorA, evaluadorB],
            [evaluadorA],
            _fechaBaseUtc);
        await SembrarEvaluacionDefinitivaAsync(
            asignaciones[evaluadorA].Id,
            criterio.RubricaEvaluacionId,
            criterio.Id,
            evaluadorA,
            88.00m,
            _fechaBaseUtc.AddMinutes(5));

        var resultadoCasoLimite = CrearResultadoProvisional(convocatoriaId, postulacionId, 88.00m, 2, _fechaBaseUtc.AddMinutes(10), coordinadorId);
        resultadoCasoLimite.RegistrarDecisionCasoLimite(
            TipoCasoLimite.EmpatePorCupo,
            seleccionado: true,
            justificacion: "Decisión formal de desempate registrada por el comité.",
            fechaDecision: _fechaBaseUtc.AddMinutes(15),
            usuarioDecisorId: coordinadorId);
        await using (var ctx = _fixture.CrearContexto())
        {
            ctx.ResultadosConsolidadosRanking.Add(resultadoCasoLimite);
            await ctx.GuardarCambiosAsync();
        }

        using var fabrica = CrearFabricaPostgreSql(_fechaBaseUtc.AddMinutes(30));
        using var clienteA = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            evaluadorA,
            roles: [RolMiembroComite],
            permisos: [PermisoCalificarEvaluaciones]);

        // Act
        var respuesta = await clienteA.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionId}/conflictos-interes",
            new { motivoJustificado = "Intento de declarar conflicto con decisión formal de caso límite." });

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        await VerificarCodigoErrorAsync(respuesta, "CONSOLIDACION_CERRADA");

        await using var ctxVerificar = _fixture.CrearContexto();
        (await ctxVerificar.ConflictosInteres.AnyAsync(c => c.PostulacionId == postulacionId)).Should().BeFalse();
    }

    // HU 39.2 (RF-39 / RF-06 / RF-10 / RN-POS-06): Conflicto de coordinador bloquea con 403 CONFLICTO_INTERES_DECISOR en excepción de evaluador único y caso límite RF-10 sin afectar otra postulación.
    [Fact]
    public async Task DecisionesConConflictoCoordinador_EnExcepcionEvaluadorUnicoRf06YCasoLimiteRf10_BloqueaAfectadasYPermiteOtraPostulacion()
    {
        // Arrange
        var programaId = UuidV7.Nuevo();
        var convocatoriaExcepcionId = UuidV7.Nuevo();
        var convocatoriaCasoLimiteId = UuidV7.Nuevo();
        var postulacionCasoLimiteP = UuidV7.Nuevo();
        var postulacionEmpateR = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var evaluador1 = UuidV7.Nuevo();

        var comite = ComiteEvaluador.Crear(
            programaId,
            convocatoriaExcepcionId,
            "Comité Bloqueos Coordinador",
            evaluador1,
            _fechaBaseUtc.AddHours(-2),
            coordinadorId);
        var miembro1 = comite.Miembros.Single();

        Guid postulacionP;
        Guid postulacionQ;

        await using (var contextoSemilla = _fixture.CrearContexto())
        {
            var entidadP = await SemillaPostulacionEvaluacionHelper.SembrarAsync(
                contextoSemilla,
                convocatoriaExcepcionId,
                programaId,
                EstadoPostulacion.EnEvaluacion,
                _fechaBaseUtc.AddHours(-4));
            var entidadQ = await SemillaPostulacionEvaluacionHelper.SembrarAsync(
                contextoSemilla,
                convocatoriaExcepcionId,
                programaId,
                EstadoPostulacion.EnEvaluacion,
                _fechaBaseUtc.AddHours(-3));

            postulacionP = entidadP.Id;
            postulacionQ = entidadQ.Id;

            contextoSemilla.ComitesEvaluadores.Add(comite);
            contextoSemilla.AsignacionesEvaluacion.AddRange(
                AsignacionEvaluacion.Crear(comite, miembro1.Id, postulacionP, _fechaBaseUtc.AddHours(-1), _fechaBaseUtc.AddDays(5), coordinadorId),
                AsignacionEvaluacion.Crear(comite, miembro1.Id, postulacionQ, _fechaBaseUtc.AddHours(-1), _fechaBaseUtc.AddDays(5), coordinadorId));
            contextoSemilla.ResultadosConsolidadosRanking.AddRange(
                CrearResultadoProvisional(convocatoriaCasoLimiteId, postulacionCasoLimiteP, 90.00m, 2, _fechaBaseUtc.AddMinutes(-10), coordinadorId),
                CrearResultadoProvisional(convocatoriaCasoLimiteId, postulacionEmpateR, 90.00m, 2, _fechaBaseUtc.AddMinutes(-9), coordinadorId));
            await contextoSemilla.GuardarCambiosAsync();
        }

        var instante = _fechaBaseUtc.AddMinutes(30);
        using var fabrica = CrearFabricaPostgreSql(
            instante,
            convocatoriaClient: CrearConvocatoriaClient(convocatoriaCasoLimiteId, EstadoConvocatoriaExterna.Cerrada, instante),
            disponibilidadClient: CrearDisponibilidadClient(convocatoriaCasoLimiteId, programaId, cupos: 1, presupuesto: 5000.00m),
            proveedorMonto: CrearProveedorMonto(
                convocatoriaCasoLimiteId,
                programaId,
                new Dictionary<Guid, decimal>
                {
                    [postulacionCasoLimiteP] = 1000.00m,
                    [postulacionEmpateR] = 1000.00m
                }),
            generadorListaEspera: Substitute.For<IGeneradorListaEsperaRanking>());

        using var clienteCoord = PostulacionesWebApplicationFactory.CrearClienteConClaims(
            fabrica,
            coordinadorId,
            roles: [RolCoordinador],
            permisos: [PermisoGestionarComites, PermisoAutorizarExcepcion, PermisoConsolidarEvaluaciones]);

        var respDeclP = await clienteCoord.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionP}/conflictos-interes",
            new { motivoJustificado = "Vínculo familiar directo del coordinador con la postulación P." });
        var respDeclCl = await clienteCoord.PostAsJsonAsync(
            $"/api/v1/postulaciones/{postulacionCasoLimiteP}/conflictos-interes",
            new { motivoJustificado = "Vínculo familiar directo del coordinador con postulación en caso límite." });

        // Act
        var respExcepcionP = await clienteCoord.PostAsJsonAsync(
            $"/api/v1/asignaciones-evaluacion/postulaciones/{postulacionP}/excepcion-evaluador-unico",
            new { justificacion = "Intento bloqueado por conflicto declarado sobre P." });
        var respCasoLimite = await clienteCoord.PostAsJsonAsync(
            $"/api/v1/rankings/convocatorias/{convocatoriaCasoLimiteId}/casos-limite/resolver",
            new
            {
                postulacionesSeleccionadasIds = new[] { postulacionEmpateR },
                justificacion = "Intento de resolver desempate donde el coordinador tiene conflicto sobre P."
            });
        var respExcepcionQ = await clienteCoord.PostAsJsonAsync(
            $"/api/v1/asignaciones-evaluacion/postulaciones/{postulacionQ}/excepcion-evaluador-unico",
            new { justificacion = "Justificación formal válida de evaluador único sobre postulación Q." });

        // Assert
        respDeclP.StatusCode.Should().Be(HttpStatusCode.Created);
        respDeclCl.StatusCode.Should().Be(HttpStatusCode.Created);
        respExcepcionP.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        await VerificarCodigoErrorAsync(respExcepcionP, "CONFLICTO_INTERES_DECISOR");
        respCasoLimite.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        await VerificarCodigoErrorAsync(respCasoLimite, "CONFLICTO_INTERES_DECISOR");
        respExcepcionQ.StatusCode.Should().Be(HttpStatusCode.Created);

        await using var contextoVerificar = _fixture.CrearContexto();
        (await contextoVerificar.ExcepcionesEvaluadorUnico.AnyAsync(e => e.PostulacionId == postulacionP)).Should().BeFalse();
        (await contextoVerificar.ExcepcionesEvaluadorUnico.AnyAsync(e => e.PostulacionId == postulacionQ)).Should().BeTrue();
    }

    private PostulacionesWebApplicationFactory CrearFabricaPostgreSql(
        DateTimeOffset instanteUtc,
        IConvocatoriaEvaluacionClient? convocatoriaClient = null,
        IDisponibilidadRankingClient? disponibilidadClient = null,
        IProveedorMontoEstimadoBeca? proveedorMonto = null,
        IGeneradorListaEsperaRanking? generadorListaEspera = null,
        IPublicadorAuditoria? publicadorAuditoria = null)
        => PostulacionesWebApplicationFactory.Crear(
            cadenaConexionPostgreSql: _fixture.CadenaConexion,
            reloj: new FakeTimeProvider(instanteUtc),
            configurarServicios: servicios =>
            {
                if (convocatoriaClient is not null)
                {
                    PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, convocatoriaClient);
                }

                if (disponibilidadClient is not null)
                {
                    PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, disponibilidadClient);
                }

                if (proveedorMonto is not null)
                {
                    PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, proveedorMonto);
                }

                if (generadorListaEspera is not null)
                {
                    PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, generadorListaEspera);
                }

                if (publicadorAuditoria is not null)
                {
                    PostulacionesWebApplicationFactory.ReemplazarServicio(servicios, publicadorAuditoria);
                }
            });

    private async Task<Domain.ConflictosInteres.Agregados.ConflictoInteres> SembrarConflictoCoordinadorAsync(
        Guid postulacionId,
        Guid coordinadorId,
        string ipOrigen)
    {
        var conflicto = Domain.ConflictosInteres.Agregados.ConflictoInteres.Registrar(
            postulacionId,
            UuidV7.Nuevo(),
            coordinadorId,
            RolConflicto.Coordinador,
            "Motivo original inmutable del coordinador declarante.",
            ipOrigen,
            _fechaBaseUtc);

        await using var contexto = _fixture.CrearContexto();
        contexto.ConflictosInteres.Add(conflicto);
        await contexto.GuardarCambiosAsync();
        return conflicto;
    }

    private async Task SembrarComiteYAsignacionesAsync(
        Guid convocatoriaId,
        Guid postulacionId,
        Guid coordinadorId,
        Guid[] usuariosMiembros,
        Guid[] usuariosAsignados,
        DateTimeOffset ahora)
    {
        var comite = ComiteEvaluador.Crear(
            UuidV7.Nuevo(),
            convocatoriaId,
            $"Comité HTTP Conflictos {Guid.NewGuid():N}",
            usuariosMiembros[0],
            ahora.AddHours(-2),
            coordinadorId);

        for (var i = 1; i < usuariosMiembros.Length; i++)
        {
            comite.AgregarMiembro(usuariosMiembros[i], TipoEvaluador.Interno, ahora.AddHours(-1).AddMinutes(i), coordinadorId);
        }

        await using var contexto = _fixture.CrearContexto();
        contexto.ComitesEvaluadores.Add(comite);

        foreach (var usuarioEval in usuariosAsignados)
        {
            var miembro = comite.Miembros.Single(m => m.UsuarioEvaluadorId == usuarioEval);
            contexto.AsignacionesEvaluacion.Add(AsignacionEvaluacion.Crear(
                comite,
                miembro.Id,
                postulacionId,
                ahora.AddMinutes(-30),
                ahora.AddDays(5),
                coordinadorId));
        }

        await contexto.GuardarCambiosAsync();
    }

    private async Task<(
        RubricaEvaluacion Rubrica,
        CriterioEvaluacion Criterio,
        ComiteEvaluador Comite,
        Dictionary<Guid, AsignacionEvaluacion> AsignacionesPorUsuario)> SembrarBaseEvaluacionAsync(
        Guid programaId,
        Guid convocatoriaId,
        Guid postulacionId,
        Guid coordinadorId,
        Guid[] usuariosComite,
        Guid[] usuariosAsignados,
        DateTimeOffset ahora)
    {
        var rubrica = RubricaEvaluacion.Crear(
            programaId,
            convocatoriaId,
            $"Rúbrica Conflictos {Guid.NewGuid():N}",
            ahora.AddHours(-3),
            coordinadorId);
        var criterio = rubrica.AgregarCriterio(
            "Evaluación integral",
            "Puntaje global 0 a 100",
            100.00m,
            0.00m,
            100.00m,
            ahora.AddHours(-2),
            coordinadorId);
        rubrica.Publicar(ahora.AddHours(-2).AddMinutes(5), coordinadorId);

        var comite = ComiteEvaluador.Crear(
            programaId,
            convocatoriaId,
            $"Comité Conflictos {Guid.NewGuid():N}",
            usuariosComite[0],
            ahora.AddHours(-2),
            coordinadorId);

        for (var i = 1; i < usuariosComite.Length; i++)
        {
            comite.AgregarMiembro(usuariosComite[i], TipoEvaluador.Interno, ahora.AddHours(-1).AddMinutes(i), coordinadorId);
        }

        var mapaAsignaciones = new Dictionary<Guid, AsignacionEvaluacion>();
        await using var contexto = _fixture.CrearContexto();
        contexto.Rubricas.Add(rubrica);
        contexto.ComitesEvaluadores.Add(comite);

        foreach (var usuario in usuariosAsignados)
        {
            var miembro = comite.Miembros.Single(m => m.UsuarioEvaluadorId == usuario);
            var asignacion = AsignacionEvaluacion.Crear(
                comite,
                miembro.Id,
                postulacionId,
                ahora.AddMinutes(-30),
                ahora.AddDays(5),
                coordinadorId);
            mapaAsignaciones[usuario] = asignacion;
            contexto.AsignacionesEvaluacion.Add(asignacion);
        }

        await contexto.GuardarCambiosAsync();
        return (rubrica, criterio, comite, mapaAsignaciones);
    }

    private async Task<Evaluacion> SembrarEvaluacionDefinitivaAsync(
        Guid asignacionId,
        Guid rubricaId,
        Guid criterioId,
        Guid evaluadorId,
        decimal puntaje,
        DateTimeOffset fechaEnvio)
    {
        await using var contexto = _fixture.CrearContexto();
        var asignacion = await contexto.AsignacionesEvaluacion.SingleAsync(a => a.Id == asignacionId);
        var rubrica = await contexto.Rubricas.Include(r => r.Criterios).SingleAsync(r => r.Id == rubricaId);

        var evaluacion = Evaluacion.CrearBorrador(
            asignacion,
            rubrica,
            [new DatosCalificacionCriterio(criterioId, puntaje, "Calificación registrada para prueba.")],
            "Comentarios generales de evaluación.",
            fechaEnvio.AddMinutes(-5),
            evaluadorId);
        asignacion.IniciarEvaluacion(fechaEnvio.AddMinutes(-5), evaluadorId);
        evaluacion.EnviarDefinitiva(rubrica, asignacion.FechaLimiteEvaluacion, fechaEnvio, evaluadorId);
        asignacion.CompletarEvaluacion(fechaEnvio, evaluadorId);

        contexto.Evaluaciones.Add(evaluacion);
        await contexto.GuardarCambiosAsync();
        return evaluacion;
    }

    private async Task SembrarResultadoConsolidadoProvisionalAsync(
        Guid convocatoriaId,
        Guid postulacionId,
        decimal puntajeConsolidado,
        int cantidadEvaluaciones,
        DateTimeOffset fechaConsolidacion,
        Guid actorId)
    {
        await using var contexto = _fixture.CrearContexto();
        contexto.ResultadosConsolidadosRanking.Add(CrearResultadoProvisional(
            convocatoriaId,
            postulacionId,
            puntajeConsolidado,
            cantidadEvaluaciones,
            fechaConsolidacion,
            actorId));
        await contexto.GuardarCambiosAsync();
    }

    private static ResultadoConsolidadoRanking CrearResultadoProvisional(
        Guid convocatoriaId,
        Guid postulacionId,
        decimal puntajeConsolidado,
        int cantidadEvaluaciones,
        DateTimeOffset fechaConsolidacion,
        Guid actorId)
        => ResultadoConsolidadoRanking.Crear(
            new ResultadoCalculoConsolidacion(
                convocatoriaId,
                postulacionId,
                excepcionEvaluadorUnico: false,
                justificacionEvaluadorUnico: null,
                autorizadorExcepcionId: null,
                cantidadEvaluacionesValidas: cantidadEvaluaciones,
                puntajeConsolidado: puntajeConsolidado,
                diferenciaEntreEvaluadores: 6.00m,
                umbralDiscrepanciaAplicado: 20.00m,
                alertaDiscrepancia: false),
            fechaConsolidacion,
            actorId);

    private static Task<HttpResponseMessage> EnviarSolicitudEndpointAsync(
        HttpClient cliente,
        string operacion,
        Guid postulacionId,
        Guid conflictoId)
        => operacion switch
        {
            "Registrar" => cliente.PostAsJsonAsync(
                $"/api/v1/postulaciones/{postulacionId}/conflictos-interes",
                new { motivoJustificado = "Relación familiar directa con el postulante." }),
            "ObtenerPorPostulacion" => cliente.GetAsync($"/api/v1/postulaciones/{postulacionId}/conflictos-interes"),
            "Listar" => cliente.GetAsync("/api/v1/conflictos-interes"),
            "AsignarDelegado" => cliente.PostAsJsonAsync(
                $"/api/v1/postulaciones/{postulacionId}/conflictos-interes/{conflictoId}/delegacion",
                new { usuarioDelegadoId = UuidV7.Nuevo(), tipoDelegado = "DIRECCION" }),
            _ => throw new ArgumentOutOfRangeException(nameof(operacion), operacion, "Operación desconocida.")
        };

    private static IConvocatoriaEvaluacionClient CrearConvocatoriaClient(
        Guid convocatoriaId,
        EstadoConvocatoriaExterna estado,
        DateTimeOffset ahora)
    {
        var client = Substitute.For<IConvocatoriaEvaluacionClient>();
        client.ObtenerVentanaRevisionAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(new VentanaRevisionConvocatoria(
                convocatoriaId,
                estado,
                ahora.AddDays(-10),
                estado == EstadoConvocatoriaExterna.Cerrada ? ahora.AddMinutes(-5) : ahora.AddDays(5)));
        return client;
    }

    private static IDisponibilidadRankingClient CrearDisponibilidadClient(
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

    private static IProveedorMontoEstimadoBeca CrearProveedorMonto(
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

    private static ClaimsPrincipal CrearPrincipal(string rol, params string[] permisos)
    {
        var claims = new List<Claim>
        {
            new("sub", UuidV7.Nuevo().ToString()),
            new("roles", rol)
        };
        claims.AddRange(permisos.Select(permiso => new Claim(EvaluadorPermisosPbac.ClaimPermissions, permiso)));

        return new ClaimsPrincipal(new ClaimsIdentity(
            claims,
            authenticationType: PostulacionesWebApplicationFactory.EsquemaAutenticacionPrueba,
            nameType: "sub",
            roleType: "roles"));
    }

    private static async Task VerificarCodigoErrorAsync(HttpResponseMessage respuesta, string codigoEsperado)
    {
        using var documento = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        documento.RootElement.GetProperty("codigo").GetString().Should().Be(codigoEsperado);
    }

    private sealed class PublicadorAuditoriaEspia : IPublicadorAuditoria
    {
        public List<EventoConflictoInteresRegistrado> EventosRegistro { get; } = [];

        public List<EventoDelegadoConflictoAsignado> EventosDelegacion { get; } = [];

        public Task PublicarConflictoInteresRegistradoAsync(
            EventoConflictoInteresRegistrado evento,
            CancellationToken cancellationToken = default)
        {
            EventosRegistro.Add(evento);
            return Task.CompletedTask;
        }

        public Task PublicarDelegadoConflictoAsignadoAsync(
            EventoDelegadoConflictoAsignado evento,
            CancellationToken cancellationToken = default)
        {
            EventosDelegacion.Add(evento);
            return Task.CompletedTask;
        }

        public Task PublicarPostulacionRecibidaAsync(
            EventoAuditoriaPostulacionRecibida evento,
            CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task PublicarRevisionDocumentalAsync(
            EventoAuditoriaRevisionDocumental evento,
            CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }
}
