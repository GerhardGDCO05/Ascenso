using System.Security.Claims;
using System.Text.Json;

namespace Ascenso.Plataforma.Api.Seguridad;

/// <summary>
/// Valida la presencia de autenticación con segundo factor (2FA/TOTP) emitida por Keycloak
/// en los claims OIDC <c>amr</c> o <c>acr</c> (RN-PLT-01).
/// </summary>
public static class VerificadorSegundoFactorJwt
{
    public static bool TieneSegundoFactorActivo(ClaimsPrincipal usuario)
    {
        ArgumentNullException.ThrowIfNull(usuario);

        var amrClaims = usuario.FindAll("amr")
            .SelectMany(c => ExtraerValores(c.Value));

        if (amrClaims.Any(v => v is "otp" or "totp" or "mfa"))
        {
            return true;
        }

        var acrClaims = usuario.FindAll("acr")
            .Select(c => c.Value.Trim());

        return acrClaims.Any(v =>
            string.Equals(v, "2fa", StringComparison.OrdinalIgnoreCase)
            || string.Equals(v, "aal2", StringComparison.OrdinalIgnoreCase)
            || string.Equals(v, "urn:ascenso:loa:2fa", StringComparison.OrdinalIgnoreCase));
    }

    internal static IEnumerable<string> ExtraerValores(string? valor)
    {
        var limpio = valor?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(limpio))
        {
            return [];
        }

        if (limpio.StartsWith('['))
        {
            try
            {
                var arreglo = JsonSerializer.Deserialize<string[]>(limpio);
                if (arreglo is not null)
                {
                    return arreglo
                        .Where(s => !string.IsNullOrWhiteSpace(s))
                        .Select(s => s.Trim().ToLowerInvariant());
                }
            }
            catch (JsonException)
            {
                // Si el claim no es JSON válido, se procesa como lista delimitada.
            }
        }

        return limpio
            .Split([',', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(s => s.ToLowerInvariant());
    }
}
