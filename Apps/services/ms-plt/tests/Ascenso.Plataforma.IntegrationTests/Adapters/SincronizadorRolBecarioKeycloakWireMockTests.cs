using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Interfaces;
using Ascenso.Plataforma.Infrastructure.Adapters.Keycloak;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace Ascenso.Plataforma.IntegrationTests.Adapters;

[Collection(ColeccionWireMock.Nombre)]
public sealed class SincronizadorRolBecarioKeycloakWireMockTests : IDisposable
{
    private static readonly Guid _postulanteId = Guid.Parse("22222222-2222-4222-8222-222222222222");
    private readonly WireMockServer _servidor = ColeccionWireMock.IniciarServidorPrecalentado();

    public void Dispose()
    {
        _servidor.Stop();
        _servidor.Dispose();
    }

    [Fact]
    public async Task AsignarRolRealmPorPostulanteIdAsync_AsignaBecarioDeFormaAditivaSinLogoutNiDelete()
    {
        ConfigurarToken();
        _servidor
            .Given(Request.Create()
                .WithPath("/admin/realms/ascenso/users")
                .WithParam("q", $"postulante_id:{_postulanteId:D}")
                .WithParam("exact", "true")
                .UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200).WithBodyAsJson(new[]
            {
                new
                {
                    id = "kc-postulante-1",
                    username = "postulante@ascenso.org",
                    attributes = new Dictionary<string, string[]>
                    {
                        ["postulante_id"] = [_postulanteId.ToString("D")]
                    }
                }
            }));

        _servidor
            .Given(Request.Create().WithPath("/admin/realms/ascenso/users/kc-postulante-1/role-mappings/realm").UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200).WithBodyAsJson(new[]
            {
                new { id = "r-post", name = "POSTULANTE" },
                new { id = "r-def", name = "default-roles-ascenso" }
            }));

        _servidor
            .Given(Request.Create().WithPath("/admin/realms/ascenso/roles/BECARIO").UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200).WithBodyAsJson(new
            {
                id = "r-becario",
                name = "BECARIO"
            }));

        _servidor
            .Given(Request.Create().WithPath("/admin/realms/ascenso/users/kc-postulante-1/role-mappings/realm").UsingPost())
            .RespondWith(Response.Create().WithStatusCode(204));

        var resultado = await CrearSincronizador().AsignarRolRealmPorPostulanteIdAsync(_postulanteId, "BECARIO");

        resultado.Should().Be(ResultadoAsignacionRolExterno.Asignado);
        _servidor.LogEntries.Should().Contain(e =>
            e.RequestMessage != null
            && e.RequestMessage.Method == "POST"
            && e.RequestMessage.Path == "/admin/realms/ascenso/users/kc-postulante-1/role-mappings/realm"
            && e.RequestMessage.Body != null
            && e.RequestMessage.Body.Contains("BECARIO", StringComparison.Ordinal)
            && !e.RequestMessage.Body.Contains("POSTULANTE", StringComparison.Ordinal));
        _servidor.LogEntries.Should().NotContain(e =>
            e.RequestMessage != null && e.RequestMessage.Method == "DELETE");
        _servidor.LogEntries.Should().NotContain(e =>
            e.RequestMessage != null && e.RequestMessage.Path.EndsWith("/logout", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AsignarRolRealmPorPostulanteIdAsync_CuandoYaTieneRol_RetornaYaTeniaRolSinPost()
    {
        ConfigurarToken();
        _servidor
            .Given(Request.Create().WithPath("/admin/realms/ascenso/users").UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200).WithBodyAsJson(new[]
            {
                new
                {
                    id = "kc-postulante-2",
                    attributes = new Dictionary<string, string[]>
                    {
                        ["postulante_id"] = [_postulanteId.ToString("D")]
                    }
                }
            }));

        _servidor
            .Given(Request.Create().WithPath("/admin/realms/ascenso/users/kc-postulante-2/role-mappings/realm").UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200).WithBodyAsJson(new[]
            {
                new { id = "r-post", name = "POSTULANTE" },
                new { id = "r-becario", name = "BECARIO" }
            }));

        var resultado = await CrearSincronizador().AsignarRolRealmPorPostulanteIdAsync(_postulanteId, "BECARIO");

        resultado.Should().Be(ResultadoAsignacionRolExterno.YaTeniaRol);
        _servidor.LogEntries.Should().NotContain(e =>
            e.RequestMessage != null
            && e.RequestMessage.Method == "POST"
            && e.RequestMessage.Path.Contains("role-mappings", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AsignarRolRealmPorPostulanteIdAsync_CuandoNoHayCoincidenciaExacta_RetornaUsuarioNoEncontrado()
    {
        ConfigurarToken();
        _servidor
            .Given(Request.Create().WithPath("/admin/realms/ascenso/users").UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200).WithBodyAsJson(new[]
            {
                new
                {
                    id = "kc-otro",
                    attributes = new Dictionary<string, string[]>
                    {
                        ["postulante_id"] = [Guid.Parse("99999999-9999-4999-8999-999999999999").ToString("D")]
                    }
                }
            }));

        var resultado = await CrearSincronizador().AsignarRolRealmPorPostulanteIdAsync(_postulanteId, "BECARIO");

        resultado.Should().Be(ResultadoAsignacionRolExterno.UsuarioNoEncontrado);
    }

    [Fact]
    public async Task AsignarRolRealmPorPostulanteIdAsync_CuandoKeycloakResponde503_LanzaDependenciaNoDisponible()
    {
        ConfigurarToken();
        _servidor
            .Given(Request.Create().WithPath("/admin/realms/ascenso/users").UsingGet())
            .RespondWith(Response.Create().WithStatusCode(503));

        var accion = () => CrearSincronizador().AsignarRolRealmPorPostulanteIdAsync(_postulanteId, "BECARIO");

        await accion.Should().ThrowAsync<DependenciaNoDisponibleException>();
    }

    private void ConfigurarToken()
    {
        _servidor
            .Given(Request.Create().WithPath("/realms/ascenso/protocol/openid-connect/token").UsingPost())
            .RespondWith(Response.Create().WithStatusCode(200).WithBodyAsJson(new { access_token = "admin-token-bec" }));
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
