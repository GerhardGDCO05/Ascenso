using System.Globalization;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Plataforma.Infrastructure.Adapters.Seguridad;

/// <summary>
/// Configuración del <em>client credentials grant</em> usado por <c>MS-PLT</c> para obtener
/// <em>Service Account Tokens</em> de Keycloak al consumir contratos internos (<c>MS-PRG</c>, <c>MS-POS</c>, <c>MS-BEC</c>).
/// </summary>
public sealed class OpcionesServiceTokenPlataforma
{
    public const string Seccion = "Keycloak:ServiceToken";

    public string TokenEndpoint { get; set; } = string.Empty;

    public string ClientId { get; set; } = string.Empty;

    public string ClientSecret { get; set; } = string.Empty;

    public int MargenRenovacionSegundos { get; set; } = 30;

    public int TimeoutSegundos { get; set; } = 3;

    public static OpcionesServiceTokenPlataforma Leer(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var endpoint = configuration[$"{Seccion}:TokenEndpoint"];
        if (string.IsNullOrWhiteSpace(endpoint))
        {
            var autoridad = configuration[$"{Seccion}:Authority"];
            if (string.IsNullOrWhiteSpace(autoridad))
            {
                autoridad = configuration["Keycloak:Authority"];
            }

            if (!string.IsNullOrWhiteSpace(autoridad))
            {
                endpoint = $"{autoridad.TrimEnd('/')}/protocol/openid-connect/token";
            }
        }

        return new OpcionesServiceTokenPlataforma
        {
            TokenEndpoint = endpoint ?? string.Empty,
            ClientId = configuration[$"{Seccion}:ClientId"] ?? string.Empty,
            ClientSecret = configuration[$"{Seccion}:ClientSecret"] ?? string.Empty,
            MargenRenovacionSegundos = LeerEntero(configuration[$"{Seccion}:MargenRenovacionSegundos"], 30),
            TimeoutSegundos = LeerEntero(configuration[$"{Seccion}:TimeoutSegundos"], 3)
        };
    }

    private static int LeerEntero(string? valor, int predeterminado)
        => int.TryParse(valor, NumberStyles.Integer, CultureInfo.InvariantCulture, out var numero)
            && numero >= 0
            ? numero
            : predeterminado;
}
