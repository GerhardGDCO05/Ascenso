using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Interfaces;
using Ascenso.Plataforma.Domain.Rbac.Servicios;
using Ascenso.Plataforma.Infrastructure.Adapters.Keycloak;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace Ascenso.Plataforma.IntegrationTests.Adapters;

[Collection(ColeccionWireMock.Nombre)]
public sealed class SincronizadorUsuariosKeycloakHttpTests : IDisposable
{
    private static readonly Guid _usuarioId = Guid.Parse("01950000-0000-7000-8000-000000009801");
    private static readonly Guid _programaId = Guid.Parse("01950000-0000-7000-8000-00000000D001");
    private static readonly string[] _accionesPrevias = ["UPDATE_PASSWORD"];

    private readonly WireMockServer _servidor = ColeccionWireMock.IniciarServidorPrecalentado();

    public void Dispose()
    {
        _servidor.Stop();
        _servidor.Dispose();
    }

    [Fact]
    public async Task CrearUsuarioAsync_Con2FaYProgramaIds_EnviaConfigureTotpAtributoYAsignaRolRealm()
    {
        // Arrange
        _servidor
            .Given(Request.Create().WithPath("/realms/ascenso/protocol/openid-connect/token").UsingPost())
            .RespondWith(Response.Create().WithStatusCode(200).WithBodyAsJson(new { access_token = "admin-token-usr" }));

        _servidor
            .Given(Request.Create().WithPath("/admin/realms/ascenso/users").WithParam("email", "coord@ascenso.org").UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200).WithBodyAsJson(Array.Empty<object>()));

        _servidor
            .Given(Request.Create().WithPath("/admin/realms/ascenso/users").UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(201)
                .WithHeader("Location", $"{_servidor.Url}/admin/realms/ascenso/users/kc-uuid-9001"));

        _servidor
            .Given(Request.Create().WithPath("/admin/realms/ascenso/users/kc-uuid-9001/role-mappings/realm").UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200).WithBodyAsJson(Array.Empty<object>()));

        _servidor
            .Given(Request.Create().WithPath("/admin/realms/ascenso/roles/COORDINADOR_PROGRAMA").UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200).WithBodyAsJson(new
            {
                id = "role-coord-uuid",
                name = CatalogoRbacSistema.RolCoordinadorPrograma
            }));

        _servidor
            .Given(Request.Create().WithPath("/admin/realms/ascenso/users/kc-uuid-9001/role-mappings/realm").UsingPost())
            .RespondWith(Response.Create().WithStatusCode(204));

        var sincronizador = CrearSincronizador();
        var solicitud = new SolicitudCreacionUsuarioKeycloak(
            _usuarioId,
            "coord@ascenso.org",
            "Laura",
            "Navarro",
            Requiere2FA: true,
            RolesCodigos: [CatalogoRbacSistema.RolCoordinadorPrograma],
            ProgramaIds: [_programaId]);

        // Act
        var resultado = await sincronizador.CrearUsuarioAsync(solicitud);

        // Assert
        resultado.KeycloakSubjectId.Should().Be("kc-uuid-9001");
        _servidor.LogEntries.Should().Contain(e =>
            e.RequestMessage != null
            && e.RequestMessage.Method == "POST"
            && e.RequestMessage.Path == "/admin/realms/ascenso/users"
            && e.RequestMessage.Body != null
            && e.RequestMessage.Body.Contains("CONFIGURE_TOTP", StringComparison.Ordinal)
            && e.RequestMessage.Body.Contains(_programaId.ToString(), StringComparison.Ordinal));
        _servidor.LogEntries.Should().Contain(e =>
            e.RequestMessage != null
            && e.RequestMessage.Method == "POST"
            && e.RequestMessage.Path == "/admin/realms/ascenso/users/kc-uuid-9001/role-mappings/realm");
    }

    [Fact]
    public async Task DesactivarUsuarioAsync_DeshabilitaCuentaYRevocaSesionesInmediatamente()
    {
        // Arrange
        _servidor
            .Given(Request.Create().WithPath("/realms/ascenso/protocol/openid-connect/token").UsingPost())
            .RespondWith(Response.Create().WithStatusCode(200).WithBodyAsJson(new { access_token = "admin-token-usr" }));

        _servidor
            .Given(Request.Create().WithPath("/admin/realms/ascenso/users/kc-uuid-9002").UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200).WithBodyAsJson(new
            {
                id = "kc-uuid-9002",
                email = "baja@ascenso.org"
            }));

        _servidor
            .Given(Request.Create().WithPath("/admin/realms/ascenso/users/kc-uuid-9002").UsingPut())
            .RespondWith(Response.Create().WithStatusCode(204));

        _servidor
            .Given(Request.Create().WithPath("/admin/realms/ascenso/users/kc-uuid-9002/logout").UsingPost())
            .RespondWith(Response.Create().WithStatusCode(204));

        var sincronizador = CrearSincronizador();

        // Act
        await sincronizador.DesactivarUsuarioAsync("kc-uuid-9002", "baja@ascenso.org");

        // Assert
        _servidor.LogEntries.Should().Contain(e =>
            e.RequestMessage != null
            && e.RequestMessage.Method == "PUT"
            && e.RequestMessage.Path == "/admin/realms/ascenso/users/kc-uuid-9002"
            && e.RequestMessage.Body != null
            && e.RequestMessage.Body.Contains("\"enabled\":false", StringComparison.Ordinal));

        _servidor.LogEntries.Should().Contain(e =>
            e.RequestMessage != null
            && e.RequestMessage.Method == "POST"
            && e.RequestMessage.Path == "/admin/realms/ascenso/users/kc-uuid-9002/logout");
    }

    [Fact]
    public async Task CrearUsuarioAsync_CuandoKeycloakFallaCon500_FallaCerrado503()
    {
        // Arrange
        _servidor
            .Given(Request.Create().WithPath("/realms/ascenso/protocol/openid-connect/token").UsingPost())
            .RespondWith(Response.Create().WithStatusCode(500));

        var sincronizador = CrearSincronizador();
        var solicitud = new SolicitudCreacionUsuarioKeycloak(
            _usuarioId,
            "error@ascenso.org",
            "Error",
            "Keycloak",
            Requiere2FA: true,
            RolesCodigos: [CatalogoRbacSistema.RolAdminFinanciero],
            ProgramaIds: []);

        // Act
        var accion = () => sincronizador.CrearUsuarioAsync(solicitud);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<DependenciaNoDisponibleException>()).Which;
        excepcion.EstadoHttp.Should().Be(503);
    }

    [Fact]
    public async Task ActualizarUsuarioAsync_PreservaAtributosPreviosYNoRevocaRolesTecnicosDeKeycloak()
    {
        // Arrange
        _servidor
            .Given(Request.Create().WithPath("/realms/ascenso/protocol/openid-connect/token").UsingPost())
            .RespondWith(Response.Create().WithStatusCode(200).WithBodyAsJson(new { access_token = "admin-token-usr" }));

        _servidor
            .Given(Request.Create().WithPath("/admin/realms/ascenso/users/kc-uuid-9003").UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200).WithBodyAsJson(new
            {
                id = "kc-uuid-9003",
                email = "editar@ascenso.org",
                requiredActions = _accionesPrevias,
                attributes = new Dictionary<string, string[]>
                {
                    ["plataforma_usuario_id"] = [_usuarioId.ToString()],
                    ["programa_ids"] = []
                }
            }));

        _servidor
            .Given(Request.Create().WithPath("/admin/realms/ascenso/users/kc-uuid-9003").UsingPut())
            .RespondWith(Response.Create().WithStatusCode(204));

        _servidor
            .Given(Request.Create().WithPath("/admin/realms/ascenso/users/kc-uuid-9003/role-mappings/realm").UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200).WithBodyAsJson(new[]
            {
                new { id = "r-default", name = "default-roles-ascenso" },
                new { id = "r-offline", name = "offline_access" },
                new { id = "r-coord", name = CatalogoRbacSistema.RolCoordinadorPrograma }
            }));

        var sincronizador = CrearSincronizador();
        var solicitud = new SolicitudActualizacionUsuarioKeycloak(
            "kc-uuid-9003",
            "editar@ascenso.org",
            Requiere2FA: true,
            RolesCodigos: [CatalogoRbacSistema.RolCoordinadorPrograma],
            ProgramaIds: [_programaId],
            RequiereRevocacionSesiones: false);

        // Act
        await sincronizador.ActualizarUsuarioAsync(solicitud);

        // Assert
        _servidor.LogEntries.Should().Contain(e =>
            e.RequestMessage != null
            && e.RequestMessage.Method == "PUT"
            && e.RequestMessage.Path == "/admin/realms/ascenso/users/kc-uuid-9003"
            && e.RequestMessage.Body != null
            && e.RequestMessage.Body.Contains("plataforma_usuario_id", StringComparison.Ordinal)
            && e.RequestMessage.Body.Contains(_programaId.ToString(), StringComparison.Ordinal));

        _servidor.LogEntries.Should().NotContain(e =>
            e.RequestMessage != null
            && e.RequestMessage.Method == "DELETE"
            && e.RequestMessage.Path == "/admin/realms/ascenso/users/kc-uuid-9003/role-mappings/realm");
    }

    private SincronizadorUsuariosKeycloakHttp CrearSincronizador()
    {
        var opciones = new OpcionesKeycloakAdmin
        {
            Habilitado = true,
            UrlBase = _servidor.Url!,
            Realm = "ascenso",
            ClientId = "ascenso-plt-admin",
            ClientSecret = "secreto",
            TimeoutSegundos = 5
        };

        var httpClient = new HttpClient
        {
            BaseAddress = new Uri($"{_servidor.Url!.TrimEnd('/')}/", UriKind.Absolute),
            Timeout = TimeSpan.FromSeconds(opciones.TimeoutSegundos)
        };

        return new SincronizadorUsuariosKeycloakHttp(
            httpClient,
            opciones,
            NullLogger<SincronizadorUsuariosKeycloakHttp>.Instance);
    }
}
