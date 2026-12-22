using System.Text.Json;
using System.Text.Json.Serialization;

namespace Ascenso.Plataforma.Infrastructure.Adapters.Seguridad;

/// <summary>
/// Obtiene y cachea el <em>Service Account Token</em> de Keycloak mediante <em>client credentials</em>.
/// Thread-safe, renovando antes de expiración e invalidable ante respuestas <c>401 Unauthorized</c>.
/// </summary>
public sealed class ProveedorServiceTokenPlataforma : IDisposable
{
    private static readonly JsonSerializerOptions _opcionesJson = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _httpClient;
    private readonly OpcionesServiceTokenPlataforma _opciones;
    private readonly TimeProvider _timeProvider;
    private readonly SemaphoreSlim _candado = new(1, 1);
    private string? _token;
    private long _expiraEnTicks;

    public ProveedorServiceTokenPlataforma(
        HttpClient httpClient,
        OpcionesServiceTokenPlataforma opciones,
        TimeProvider? timeProvider = null)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _opciones = opciones ?? throw new ArgumentNullException(nameof(opciones));
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public async Task<string> ObtenerTokenAsync(CancellationToken cancellationToken = default)
    {
        if (TieneTokenVigente())
        {
            return Volatile.Read(ref _token)!;
        }

        await _candado.WaitAsync(cancellationToken);
        try
        {
            if (TieneTokenVigente())
            {
                return Volatile.Read(ref _token)!;
            }

            return await SolicitarTokenAsync(cancellationToken);
        }
        finally
        {
            _candado.Release();
        }
    }

    /// <summary>
    /// Descarta el token cacheado para forzar una nueva solicitud en la próxima invocación.
    /// </summary>
    public void Invalidar()
    {
        Volatile.Write(ref _token, null);
        Volatile.Write(ref _expiraEnTicks, 0);
    }

    public void Dispose()
    {
        _candado.Dispose();
    }

    private bool TieneTokenVigente()
    {
        var token = Volatile.Read(ref _token);
        if (string.IsNullOrWhiteSpace(token))
        {
            return false;
        }

        var expiraEn = new DateTimeOffset(Volatile.Read(ref _expiraEnTicks), TimeSpan.Zero);
        var margen = TimeSpan.FromSeconds(Math.Max(0, _opciones.MargenRenovacionSegundos));

        return _timeProvider.GetUtcNow() < expiraEn - margen;
    }

    private async Task<string> SolicitarTokenAsync(CancellationToken cancellationToken)
    {
        if (!Uri.TryCreate(_opciones.TokenEndpoint, UriKind.Absolute, out var endpoint))
        {
            throw new HttpRequestException(
                "El endpoint de Service Token de Keycloak no está configurado correctamente.");
        }

        if (string.IsNullOrWhiteSpace(_opciones.ClientId)
            || string.IsNullOrWhiteSpace(_opciones.ClientSecret))
        {
            throw new HttpRequestException(
                "Las credenciales de Service Token de Keycloak no están configuradas.");
        }

        using var contenido = new FormUrlEncodedContent(
        [
            new KeyValuePair<string, string>("grant_type", "client_credentials"),
            new KeyValuePair<string, string>("client_id", _opciones.ClientId),
            new KeyValuePair<string, string>("client_secret", _opciones.ClientSecret)
        ]);

        using var respuesta = await _httpClient.PostAsync(endpoint, contenido, cancellationToken);
        var cuerpo = await respuesta.Content.ReadAsStringAsync(cancellationToken);

        if (!respuesta.IsSuccessStatusCode)
        {
            throw new HttpRequestException(
                $"Keycloak rechazó la solicitud de Service Token con HTTP {(int)respuesta.StatusCode}.",
                inner: null,
                respuesta.StatusCode);
        }

        RespuestaToken? resultado;
        try
        {
            resultado = JsonSerializer.Deserialize<RespuestaToken>(cuerpo, _opcionesJson);
        }
        catch (JsonException ex)
        {
            throw new HttpRequestException(
                "Keycloak devolvió una respuesta de Service Token inválida.",
                ex);
        }

        if (resultado is null
            || string.IsNullOrWhiteSpace(resultado.AccessToken)
            || resultado.ExpiresIn <= 0)
        {
            throw new HttpRequestException(
                "Keycloak devolvió un Service Token sin datos de vigencia válidos.");
        }

        var expiraEn = _timeProvider.GetUtcNow().AddSeconds(resultado.ExpiresIn);
        Volatile.Write(ref _token, resultado.AccessToken);
        Volatile.Write(ref _expiraEnTicks, expiraEn.UtcTicks);

        return resultado.AccessToken;
    }

    private sealed record RespuestaToken
    {
        [JsonPropertyName("access_token")]
        public string AccessToken { get; init; } = string.Empty;

        [JsonPropertyName("expires_in")]
        public int ExpiresIn { get; init; }
    }
}
