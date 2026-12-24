using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Ascenso.Plataforma.Domain.Excepciones;

namespace Ascenso.Plataforma.Infrastructure.Adapters.Keycloak;

/// <summary>
/// Utilidades HTTP compartidas entre adaptadores administrativos de Keycloak Admin REST API.
/// </summary>
internal static class KeycloakAdminHttpHelper
{
    public static async Task<string> ObtenerTokenAdminAsync(
        HttpClient httpClient,
        OpcionesKeycloakAdmin opciones,
        CancellationToken ct)
    {
        var formulario = new Dictionary<string, string>
        {
            ["grant_type"] = "client_credentials",
            ["client_id"] = opciones.ClientId,
            ["client_secret"] = opciones.ClientSecret
        };

        using var peticion = new HttpRequestMessage(
            HttpMethod.Post,
            $"realms/{Uri.EscapeDataString(opciones.Realm)}/protocol/openid-connect/token")
        {
            Content = new FormUrlEncodedContent(formulario)
        };

        using var respuesta = await httpClient.SendAsync(peticion, ct);
        AsegurarRespuestaExitosa(respuesta, "obtener token administrativo de Keycloak");

        var cuerpo = await respuesta.Content.ReadFromJsonAsync<TokenAdminRespuesta>(cancellationToken: ct);
        if (cuerpo is null || string.IsNullOrWhiteSpace(cuerpo.AccessToken))
        {
            throw new DependenciaNoDisponibleException("El servicio de identidad devolvió una respuesta inválida.");
        }

        return cuerpo.AccessToken;
    }

    public static HttpRequestMessage CrearPeticion(HttpMethod metodo, string rutaRelativa, string token)
    {
        var peticion = new HttpRequestMessage(metodo, rutaRelativa);
        peticion.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return peticion;
    }

    public static HttpRequestMessage CrearPeticionJson<T>(
        HttpMethod metodo,
        string rutaRelativa,
        string token,
        T cuerpo)
    {
        var peticion = CrearPeticion(metodo, rutaRelativa, token);
        peticion.Content = JsonContent.Create(cuerpo);
        return peticion;
    }

    public static void AsegurarRespuestaExitosa(HttpResponseMessage respuesta, string operacion)
    {
        if (respuesta.IsSuccessStatusCode)
        {
            return;
        }

        throw new DependenciaNoDisponibleException(
            $"El servicio de identidad respondió con HTTP {(int)respuesta.StatusCode} al intentar {operacion}.");
    }

    private sealed class TokenAdminRespuesta
    {
        [JsonPropertyName("access_token")]
        public string AccessToken { get; init; } = string.Empty;
    }
}
