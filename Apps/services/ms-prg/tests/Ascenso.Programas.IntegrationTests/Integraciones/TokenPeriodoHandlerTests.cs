using System.Net;
using System.Net.Http.Json;
using Ascenso.Programas.Infrastructure.Adapters.Integraciones;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Programas.IntegrationTests.Integraciones;

public sealed class TokenPeriodoHandlerTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SoloConsultaElPeriodoConTokenDeServicio(bool autorizado)
    {
        var configuracion = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Keycloak:ServiceToken:TokenEndpoint"] = "https://identidad.test/token",
            ["Keycloak:ServiceToken:ClientId"] = "ms-prg-internal",
            ["Keycloak:ServiceToken:ClientSecret"] = "prueba"
        }).Build();
        var llamadas = 0;
        using var handler = new TokenPeriodoHandler(new Fabrica(autorizado), configuracion)
        {
            InnerHandler = new Transporte((peticion, _) =>
            {
                llamadas++;
                Assert.Equal("Bearer prueba-s2s", peticion.Headers.Authorization?.ToString());
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
            })
        };
        using var cliente = new HttpClient(handler);
        const string ruta = "https://plataforma.test/internal/v1/periodos-academicos/actual";
        if (autorizado)
        {
            using var resultado = await cliente.GetAsync(ruta);
            Assert.True(resultado.IsSuccessStatusCode);
        }
        else
        {
            await Assert.ThrowsAsync<HttpRequestException>(() => cliente.GetAsync(ruta));
        }

        Assert.Equal(autorizado ? 1 : 0, llamadas);
    }

    private sealed class Fabrica(bool autorizado) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(new Transporte(async (peticion, ct) =>
        {
            Assert.Equal(HttpMethod.Post, peticion.Method);
            Assert.Equal("https://identidad.test/token", peticion.RequestUri?.AbsoluteUri);
            var formulario = await peticion.Content!.ReadAsStringAsync(ct);
            Assert.Contains("grant_type=client_credentials", formulario, StringComparison.Ordinal);
            Assert.Contains("client_id=ms-prg-internal", formulario, StringComparison.Ordinal);
            return new HttpResponseMessage(autorizado ? HttpStatusCode.OK : HttpStatusCode.Unauthorized)
            {
                Content = JsonContent.Create(new { access_token = "prueba-s2s" })
            };
        }));
    }

    private sealed class Transporte(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> enviar)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => enviar(request, cancellationToken);
    }
}
