using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Programas.Infrastructure.Adapters.Integraciones;

/// <summary>Credenciales propias de MS-PRG, exclusivamente para la consulta interna de períodos.</summary>
public sealed class TokenPeriodoHandler(IHttpClientFactory clientes, IConfiguration configuracion)
    : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var opciones = configuracion.GetSection("Keycloak:ServiceToken");
        var id = opciones["ClientId"];
        var secreto = opciones["ClientSecret"];
        if (!Uri.TryCreate(opciones["TokenEndpoint"], UriKind.Absolute, out var endpoint)
            || !EsSeguro(endpoint) || request.RequestUri is null || !EsSeguro(request.RequestUri)
            || string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(secreto))
        {
            throw new HttpRequestException("Configuración de autenticación de períodos incompleta o insegura.");
        }

        using var cliente = clientes.CreateClient("KeycloakPeriodos");
        using var formulario = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "client_credentials",
            ["client_id"] = id,
            ["client_secret"] = secreto
        });
        using var respuesta = await cliente.PostAsync(endpoint, formulario, cancellationToken);
        respuesta.EnsureSuccessStatusCode();
        var token = await respuesta.Content.ReadFromJsonAsync<Token>(cancellationToken);
        if (string.IsNullOrWhiteSpace(token?.Valor))
        {
            throw new HttpRequestException("Keycloak no entregó un token de servicio.");
        }

        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Valor);
        return await base.SendAsync(request, cancellationToken);
    }

    private static bool EsSeguro(Uri uri) =>
        uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback);

    private sealed record Token([property: JsonPropertyName("access_token")] string? Valor);
}
