using Ascenso.Plataforma.Application.Comunicaciones.Interfaces;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Infrastructure.Adapters.Keycloak;
using Ascenso.Plataforma.Infrastructure.Adapters.Referencias;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace Ascenso.Plataforma.IntegrationTests.Adapters;

// RF-29 / RF-30: MS-PLT obtiene de MS-POS el dueño del expediente y registra postulante_id en Keycloak.
[Collection(ColeccionWireMock.Nombre)]
public sealed class VinculacionPostulanteKeycloakYMsPosWireMockTests : IDisposable
{
    private static readonly Guid _usuarioId = Guid.Parse("11111111-1111-4111-8111-111111111111");
    private static readonly Guid _postulanteId = Guid.Parse("22222222-2222-4222-8222-222222222222");
    private readonly WireMockServer _servidor = ColeccionWireMock.IniciarServidorPrecalentado();

    public void Dispose()
    {
        _servidor.Stop();
        _servidor.Dispose();
    }

    [Fact]
    public async Task VincularPostulanteId_SinAtributo_LoAgregaConservandoCorreoYOtrosAtributos()
    {
        // Arrange
        ConfigurarToken();
        ConfigurarUsuario(new Dictionary<string, string[]> { ["programa_ids"] = ["p-1"] });
        _servidor.Given(Request.Create().WithPath($"/admin/realms/ascenso/users/{_usuarioId:D}").UsingPut())
            .RespondWith(Response.Create().WithStatusCode(204));

        // Act
        var resultado = await CrearResolvedor().VincularPostulanteIdAsync(_usuarioId, _postulanteId);

        // Assert
        resultado.Should().Be(ResultadoVinculacionPostulante.Vinculado);
        var put = _servidor.LogEntries.Should().ContainSingle(e => e.RequestMessage != null && e.RequestMessage.Method == "PUT")
            .Subject.RequestMessage!.Body!;
        put.Should().Contain(_postulanteId.ToString("D"))
            .And.Contain("lucia@ascenso.local")
            .And.Contain("programa_ids")
            .And.Contain("firstName")
            .And.Contain("Rojas");
    }

    [Fact]
    public async Task VincularPostulanteId_YaVinculadoOConOtroPostulante_NoReescribe()
    {
        // Arrange
        ConfigurarToken();
        ConfigurarUsuario(new Dictionary<string, string[]> { ["postulante_id"] = [_postulanteId.ToString("D")] });

        // Act
        var mismo = await CrearResolvedor().VincularPostulanteIdAsync(_usuarioId, _postulanteId);
        var otro = await CrearResolvedor().VincularPostulanteIdAsync(_usuarioId, Guid.NewGuid());

        // Assert
        mismo.Should().Be(ResultadoVinculacionPostulante.YaVinculado);
        otro.Should().Be(ResultadoVinculacionPostulante.VinculadoAOtroPostulante);
        _servidor.LogEntries.Should().NotContain(e => e.RequestMessage != null && e.RequestMessage.Method == "PUT");
    }

    [Fact]
    public async Task VincularPostulanteId_UsuarioInexistente_RetornaUsuarioNoEncontrado()
    {
        // Arrange
        ConfigurarToken();
        _servidor.Given(Request.Create().WithPath($"/admin/realms/ascenso/users/{_usuarioId:D}").UsingGet())
            .RespondWith(Response.Create().WithStatusCode(404));

        // Act
        var resultado = await CrearResolvedor().VincularPostulanteIdAsync(_usuarioId, _postulanteId);

        // Assert
        resultado.Should().Be(ResultadoVinculacionPostulante.UsuarioNoEncontrado);
    }

    [Fact]
    public async Task DirectorioMsPos_200DevuelveUsuario_404DevuelveNull_500LanzaDependenciaNoDisponible()
    {
        // Arrange
        var noExiste = Guid.NewGuid();
        var caido = Guid.NewGuid();
        _servidor.Given(Request.Create().WithPath($"/internal/v1/postulantes/{_postulanteId:D}/usuario").UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200)
                .WithBodyAsJson(new { postulanteId = _postulanteId, usuarioId = _usuarioId }));
        _servidor.Given(Request.Create().WithPath($"/internal/v1/postulantes/{noExiste:D}/usuario").UsingGet())
            .RespondWith(Response.Create().WithStatusCode(404));
        _servidor.Given(Request.Create().WithPath($"/internal/v1/postulantes/{caido:D}/usuario").UsingGet())
            .RespondWith(Response.Create().WithStatusCode(500));
        var directorio = CrearDirectorio(habilitado: true);

        // Act
        var encontrado = await directorio.ObtenerUsuarioIdAsync(_postulanteId);
        var ausente = await directorio.ObtenerUsuarioIdAsync(noExiste);
        var accionCaido = () => directorio.ObtenerUsuarioIdAsync(caido);

        // Assert
        encontrado.Should().Be(_usuarioId);
        ausente.Should().BeNull();
        await accionCaido.Should().ThrowAsync<DependenciaNoDisponibleException>();
    }

    [Fact]
    public async Task DirectorioMsPos_Deshabilitado_NoLlamaAlServicio()
    {
        // Act
        var resultado = await CrearDirectorio(habilitado: false).ObtenerUsuarioIdAsync(_postulanteId);

        // Assert
        resultado.Should().BeNull();
        _servidor.LogEntries.Should().BeEmpty();
    }

    private void ConfigurarToken() =>
        _servidor.Given(Request.Create().WithPath("/realms/ascenso/protocol/openid-connect/token").UsingPost())
            .RespondWith(Response.Create().WithStatusCode(200).WithBodyAsJson(new { access_token = "admin-token" }));

    private void ConfigurarUsuario(Dictionary<string, string[]> atributos) =>
        _servidor.Given(Request.Create().WithPath($"/admin/realms/ascenso/users/{_usuarioId:D}").UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200).WithBodyAsJson(new
            {
                id = _usuarioId.ToString("D"),
                username = "lucia",
                email = "lucia@ascenso.local",
                firstName = "Lucía",
                lastName = "Rojas",
                enabled = true,
                attributes = atributos
            }));

    private HttpClient CrearHttpClient() =>
        new()
        {
            BaseAddress = new Uri($"{_servidor.Url!.TrimEnd('/')}/", UriKind.Absolute),
            Timeout = TimeSpan.FromSeconds(5)
        };

    private ResolvedorUsuarioPostulanteKeycloakHttp CrearResolvedor() =>
        new(
            CrearHttpClient(),
            new OpcionesKeycloakAdmin
            {
                Habilitado = true,
                UrlBase = _servidor.Url!,
                Realm = "ascenso",
                ClientId = "ascenso-plt-admin",
                ClientSecret = "secreto",
                TimeoutSegundos = 5
            },
            NullLogger<ResolvedorUsuarioPostulanteKeycloakHttp>.Instance);

    private DirectorioPostulantesHttpClient CrearDirectorio(bool habilitado)
    {
        var fabrica = Substitute.For<IHttpClientFactory>();
        fabrica.CreateClient(VerificadorTitularidadReferenciaHttpClient.ClientePostulaciones).Returns(_ => CrearHttpClient());
        var opciones = new OpcionesReferenciasExternas
        {
            Postulaciones = new OpcionesServicioReferencia
            {
                Habilitado = habilitado,
                UrlBase = _servidor.Url!,
                UsaServiceToken = false
            }
        };

        return new DirectorioPostulantesHttpClient(
            fabrica,
            opciones,
            proveedorServiceToken: null,
            NullLogger<DirectorioPostulantesHttpClient>.Instance);
    }
}
