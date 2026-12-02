using System.Net;
using System.Text;
using Ascenso.Postulaciones.Infrastructure.Adapters.Seguridad;
using FluentAssertions;

namespace Ascenso.Postulaciones.IntegrationTests.Adapters;

public sealed class TokenServicioDelegatingHandlerTests
{
    [Fact]
    public async Task Debe_AdjuntarBearerTokenEInvalidarAnte401_Cuando_EjecutaSolicitudes()
    {
        var solicitudesToken = 0;
        using var tokenHttpClient = new HttpClient(new HandlerFalso(_ =>
        {
            solicitudesToken++;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    $$"""{"access_token":"jwt-{{solicitudesToken}}","expires_in":300,"token_type":"Bearer"}""",
                    Encoding.UTF8,
                    "application/json")
            };
        }));

        using var proveedor = new ServiceTokenProvider(tokenHttpClient, new ServiceTokenOptions
        {
            TokenEndpoint = "https://auth.local/realms/ascenso/protocol/openid-connect/token",
            ClientId = "ms-pos",
            ClientSecret = "secreto"
        });

        var tokensRecibidos = new List<string?>();
        var llamadasDestino = 0;
        using var delegatingHandler = new TokenServicioDelegatingHandler(proveedor)
        {
            InnerHandler = new HandlerFalso(req =>
            {
                llamadasDestino++;
                tokensRecibidos.Add(req.Headers.Authorization?.ToString());
                return new HttpResponseMessage(
                    llamadasDestino == 1 ? HttpStatusCode.Unauthorized : HttpStatusCode.OK);
            })
        };
        using var cliente = new HttpClient(delegatingHandler);

        var primera = await cliente.GetAsync(new Uri("https://ms-prg.local/internal/v1/convocatorias/abiertas"));
        var segunda = await cliente.GetAsync(new Uri("https://ms-prg.local/internal/v1/convocatorias/abiertas"));

        primera.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        segunda.StatusCode.Should().Be(HttpStatusCode.OK);
        tokensRecibidos.Should().Equal("Bearer jwt-1", "Bearer jwt-2");
        solicitudesToken.Should().Be(2);
    }

    [Fact]
    public async Task Debe_PropagarHttpRequestExceptionSinSecreto_Cuando_FallaKeycloak()
    {
        const string secreto = "secreto-oculto";
        using var tokenHttpClient = new HttpClient(new HandlerFalso(_ =>
            new HttpResponseMessage(HttpStatusCode.InternalServerError)));

        using var proveedor = new ServiceTokenProvider(tokenHttpClient, new ServiceTokenOptions
        {
            TokenEndpoint = "https://auth.local/realms/ascenso/protocol/openid-connect/token",
            ClientId = "ms-pos",
            ClientSecret = secreto
        });

        using var delegatingHandler = new TokenServicioDelegatingHandler(proveedor)
        {
            InnerHandler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.OK))
        };
        using var cliente = new HttpClient(delegatingHandler);

        var accion = () => cliente.GetAsync(new Uri("https://ms-prg.local/internal/v1/convocatorias/abiertas"));

        var excepcion = await accion.Should().ThrowAsync<HttpRequestException>();
        excepcion.Which.Message.Should().NotContain(secreto);
    }

    private sealed class HandlerFalso(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
            => Task.FromResult(responder(request));
    }
}
