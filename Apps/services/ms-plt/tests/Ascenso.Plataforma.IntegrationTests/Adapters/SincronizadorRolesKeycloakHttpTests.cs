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
public sealed class SincronizadorRolesKeycloakHttpTests : IDisposable
{
    private readonly WireMockServer _servidor = ColeccionWireMock.IniciarServidorPrecalentado();

    public void Dispose()
    {
        _servidor.Stop();
        _servidor.Dispose();
    }

    [Fact]
    public async Task SincronizarRolAsync_ConRevocacionSensible_CreaRolAsignaComposites2FaYRevocaSesiones()
    {
        // Arrange
        _servidor
            .Given(Request.Create().WithPath("/realms/ascenso/protocol/openid-connect/token").UsingPost())
            .RespondWith(Response.Create().WithStatusCode(200).WithBodyAsJson(new { access_token = "admin-token-123" }));

        _servidor
            .Given(Request.Create().WithPath("/admin/realms/ascenso/roles/ASISTENTE_SEGUIMIENTO").UsingGet())
            .RespondWith(Response.Create().WithStatusCode(404));

        _servidor
            .Given(Request.Create().WithPath("/admin/realms/ascenso/roles").UsingPost())
            .RespondWith(Response.Create().WithStatusCode(201));

        _servidor
            .Given(Request.Create().WithPath("/admin/realms/ascenso/clients").WithParam("clientId", "ascenso-permissions").UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200).WithBodyAsJson(new[]
            {
                new { id = "client-uuid-perms", clientId = "ascenso-permissions" }
            }));

        _servidor
            .Given(Request.Create().WithPath("/admin/realms/ascenso/clients/client-uuid-perms/roles").UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200).WithBodyAsJson(new[]
            {
                new
                {
                    id = "perm-1",
                    name = CatalogoRbacSistema.PermisoConvocatoriasLeer,
                    clientRole = true,
                    containerId = "client-uuid-perms"
                },
                new
                {
                    id = "perm-2",
                    name = CatalogoRbacSistema.PermisoMensajeriaAtenderBecas,
                    clientRole = true,
                    containerId = "client-uuid-perms"
                }
            }));

        _servidor
            .Given(Request.Create().WithPath("/admin/realms/ascenso/roles/ASISTENTE_SEGUIMIENTO/composites").UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200).WithBodyAsJson(Array.Empty<object>()));

        _servidor
            .Given(Request.Create().WithPath("/admin/realms/ascenso/roles/EXIGE_2FA").UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200).WithBodyAsJson(new
            {
                id = "role-exige-2fa",
                name = "EXIGE_2FA",
                clientRole = false
            }));

        _servidor
            .Given(Request.Create().WithPath("/admin/realms/ascenso/roles/ASISTENTE_SEGUIMIENTO/composites").UsingPost())
            .RespondWith(Response.Create().WithStatusCode(204));

        _servidor
            .Given(Request.Create().WithPath("/admin/realms/ascenso/roles/ASISTENTE_SEGUIMIENTO/users").UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200).WithBodyAsJson(new[]
            {
                new { id = "usuario-kc-01" }
            }));

        _servidor
            .Given(Request.Create().WithPath("/admin/realms/ascenso/users/usuario-kc-01/logout").UsingPost())
            .RespondWith(Response.Create().WithStatusCode(204));

        var sincronizador = CrearSincronizador();
        var solicitud = new SolicitudSincronizacionRolKeycloak(
            "ASISTENTE_SEGUIMIENTO",
            "Asistente de Seguimiento",
            "Soporte operativo",
            Exige2FA: true,
            PermisosCodigos:
            [
                CatalogoRbacSistema.PermisoConvocatoriasLeer,
                CatalogoRbacSistema.PermisoMensajeriaAtenderBecas
            ],
            RequiereRevocacionSesiones: true);

        // Act
        await sincronizador.SincronizarRolAsync(solicitud);

        // Assert
        _servidor.LogEntries.Should().Contain(e =>
            e.RequestMessage != null
            && e.RequestMessage.Method == "POST"
            && e.RequestMessage.Path == "/admin/realms/ascenso/roles");
        _servidor.LogEntries.Should().Contain(e =>
            e.RequestMessage != null
            && e.RequestMessage.Method == "POST"
            && e.RequestMessage.Path == "/admin/realms/ascenso/roles/ASISTENTE_SEGUIMIENTO/composites"
            && e.RequestMessage.Body != null
            && e.RequestMessage.Body.Contains("EXIGE_2FA", StringComparison.Ordinal));
        _servidor.LogEntries.Should().Contain(e =>
            e.RequestMessage != null
            && e.RequestMessage.Method == "POST"
            && e.RequestMessage.Path == "/admin/realms/ascenso/users/usuario-kc-01/logout");
    }

    [Fact]
    public async Task SincronizarRolAsync_CuandoKeycloakRespondeError500_FallaCerradoConDependenciaNoDisponible503()
    {
        // Arrange
        _servidor
            .Given(Request.Create().WithPath("/realms/ascenso/protocol/openid-connect/token").UsingPost())
            .RespondWith(Response.Create().WithStatusCode(500));

        var sincronizador = CrearSincronizador();
        var solicitud = new SolicitudSincronizacionRolKeycloak(
            "ROL_FALLIDO",
            "Rol Fallido",
            "Keycloak caído",
            Exige2FA: false,
            PermisosCodigos: [CatalogoRbacSistema.PermisoConvocatoriasLeer],
            RequiereRevocacionSesiones: false);

        // Act
        var accion = () => sincronizador.SincronizarRolAsync(solicitud);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<DependenciaNoDisponibleException>()).Which;
        excepcion.EstadoHttp.Should().Be(503);
        excepcion.Codigo.Should().Be(DependenciaNoDisponibleException.CodigoError);
    }

    [Fact]
    public async Task EliminarRolAsync_ConUsuariosAsignados_RevocaSesionesYEliminaRolEnKeycloak()
    {
        // Arrange
        _servidor
            .Given(Request.Create().WithPath("/realms/ascenso/protocol/openid-connect/token").UsingPost())
            .RespondWith(Response.Create().WithStatusCode(200).WithBodyAsJson(new { access_token = "admin-token-123" }));

        _servidor
            .Given(Request.Create().WithPath("/admin/realms/ascenso/roles/ROL_BORRABLE/users").UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200).WithBodyAsJson(new[]
            {
                new { id = "usuario-kc-99" }
            }));

        _servidor
            .Given(Request.Create().WithPath("/admin/realms/ascenso/users/usuario-kc-99/logout").UsingPost())
            .RespondWith(Response.Create().WithStatusCode(204));

        _servidor
            .Given(Request.Create().WithPath("/admin/realms/ascenso/roles/ROL_BORRABLE").UsingDelete())
            .RespondWith(Response.Create().WithStatusCode(204));

        var sincronizador = CrearSincronizador();

        // Act
        await sincronizador.EliminarRolAsync("ROL_BORRABLE");

        // Assert
        _servidor.LogEntries.Should().Contain(e =>
            e.RequestMessage != null
            && e.RequestMessage.Method == "POST"
            && e.RequestMessage.Path == "/admin/realms/ascenso/users/usuario-kc-99/logout");
        _servidor.LogEntries.Should().Contain(e =>
            e.RequestMessage != null
            && e.RequestMessage.Method == "DELETE"
            && e.RequestMessage.Path == "/admin/realms/ascenso/roles/ROL_BORRABLE");
    }

    private SincronizadorRolesKeycloakHttp CrearSincronizador()
    {
        var opciones = new OpcionesKeycloakAdmin
        {
            Habilitado = true,
            UrlBase = _servidor.Url!,
            Realm = "ascenso",
            ClientId = "ascenso-plt-admin",
            ClientSecret = "secret-de-prueba",
            ClientePermisos = "ascenso-permissions",
            RolMarca2Fa = "EXIGE_2FA",
            TimeoutSegundos = 5
        };

        var httpClient = new HttpClient
        {
            BaseAddress = new Uri($"{_servidor.Url!.TrimEnd('/')}/", UriKind.Absolute),
            Timeout = TimeSpan.FromSeconds(opciones.TimeoutSegundos)
        };

        return new SincronizadorRolesKeycloakHttp(
            httpClient,
            opciones,
            NullLogger<SincronizadorRolesKeycloakHttp>.Instance);
    }
}
