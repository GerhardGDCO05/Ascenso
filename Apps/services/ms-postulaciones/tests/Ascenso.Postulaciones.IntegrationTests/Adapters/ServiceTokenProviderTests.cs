using System.Net;
using System.Text;
using Ascenso.Postulaciones.Infrastructure.Adapters.Seguridad;
using FluentAssertions;

namespace Ascenso.Postulaciones.IntegrationTests.Adapters;

public sealed class ServiceTokenProviderTests
{
    [Fact]
    public async Task Debe_ReutilizarTokenCacheado_Cuando_SigueVigente()
    {
        var llamadas = 0;
        using var httpClient = new HttpClient(new HandlerContado(_ =>
        {
            llamadas++;
            return RespuestaToken($"token-{llamadas}", 300);
        }));
        using var proveedor = new ServiceTokenProvider(httpClient, CrearOpciones());

        var primero = await proveedor.ObtenerTokenAsync();
        var segundo = await proveedor.ObtenerTokenAsync();

        primero.Should().Be("token-1");
        segundo.Should().Be("token-1");
        llamadas.Should().Be(1);
    }

    [Fact]
    public async Task Debe_RenovarAnticipadamente_Cuando_ExpiresInEsMenorOIgualAlMargen()
    {
        var llamadas = 0;
        using var httpClient = new HttpClient(new HandlerContado(_ =>
        {
            llamadas++;
            return RespuestaToken($"token-{llamadas}", 30);
        }));
        using var proveedor = new ServiceTokenProvider(httpClient, CrearOpciones(margen: 30));

        var primero = await proveedor.ObtenerTokenAsync();
        var segundo = await proveedor.ObtenerTokenAsync();

        primero.Should().Be("token-1");
        segundo.Should().Be("token-2");
        llamadas.Should().Be(2);
    }

    [Fact]
    public async Task Debe_SolicitarNuevoToken_Cuando_SeInvalidaCache()
    {
        var llamadas = 0;
        using var httpClient = new HttpClient(new HandlerContado(_ =>
        {
            llamadas++;
            return RespuestaToken($"token-{llamadas}", 300);
        }));
        using var proveedor = new ServiceTokenProvider(httpClient, CrearOpciones());

        var primero = await proveedor.ObtenerTokenAsync();
        proveedor.Invalidar();
        var segundo = await proveedor.ObtenerTokenAsync();

        primero.Should().Be("token-1");
        segundo.Should().Be("token-2");
        llamadas.Should().Be(2);
    }

    [Fact]
    public async Task Debe_LanzarHttpRequestExceptionSinSecreto_Cuando_KeycloakResponde400()
    {
        const string secreto = "secreto-super-sensible";
        using var httpClient = new HttpClient(new HandlerContado(_ =>
            new HttpResponseMessage(HttpStatusCode.BadRequest)
            {
                Content = new StringContent("{\"error\":\"invalid_client\"}", Encoding.UTF8, "application/json")
            }));
        using var proveedor = new ServiceTokenProvider(httpClient, CrearOpciones(clientSecret: secreto));

        var accion = () => proveedor.ObtenerTokenAsync();

        var excepcion = await accion.Should().ThrowAsync<HttpRequestException>();
        excepcion.Which.Message.Should().NotContain(secreto);
    }

    [Fact]
    public async Task Debe_LanzarHttpRequestException_Cuando_CredencialesEstanVacias()
    {
        using var httpClient = new HttpClient(new HandlerContado(_ =>
            RespuestaToken("no-deberia-llamarse", 300)));
        using var proveedor = new ServiceTokenProvider(httpClient, CrearOpciones(clientSecret: string.Empty));

        var accion = () => proveedor.ObtenerTokenAsync();

        await accion.Should().ThrowAsync<HttpRequestException>();
    }

    private static ServiceTokenOptions CrearOpciones(
        string clientSecret = "secreto-valido",
        int margen = 30)
        => new()
        {
            TokenEndpoint = "https://auth.local/realms/ascenso/protocol/openid-connect/token",
            ClientId = "ms-pos",
            ClientSecret = clientSecret,
            MargenRenovacionSegundos = margen,
            TimeoutSegundos = 3
        };

    private static HttpResponseMessage RespuestaToken(string token, int expiresIn)
        => new(HttpStatusCode.OK)
        {
            Content = new StringContent(
                $$"""{"access_token":"{{token}}","expires_in":{{expiresIn}},"token_type":"Bearer"}""",
                Encoding.UTF8,
                "application/json")
        };

    private sealed class HandlerContado(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
            => Task.FromResult(responder(request));
    }
}
