using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;

namespace Ascenso.Postulaciones.Api.Seguridad;

/// <summary>
/// Evaluador PBAC compartido para validar permisos atómicos en el claim <c>permissions</c> del JWT.
/// </summary>
public static class EvaluadorPermisosPbac
{
    public const string ClaimPermissions = "permissions";

    private static readonly char[] _delimitadoresPermisos = [',', ' '];

    public static bool TienePermiso(ClaimsPrincipal usuario, string permisoRequerido)
    {
        ArgumentNullException.ThrowIfNull(usuario);
        ArgumentException.ThrowIfNullOrWhiteSpace(permisoRequerido);

        var esperado = permisoRequerido.Trim().ToLowerInvariant();

        return usuario.FindAll(ClaimPermissions)
            .SelectMany(claim => ExtraerValores(claim.Value))
            .Any(valor => string.Equals(valor, esperado, StringComparison.Ordinal));
    }

    public static bool TieneAlgunoDePermisos(ClaimsPrincipal usuario, params string[] permisosRequeridos)
    {
        ArgumentNullException.ThrowIfNull(usuario);
        ArgumentNullException.ThrowIfNull(permisosRequeridos);

        if (permisosRequeridos.Length == 0)
        {
            throw new ArgumentException("Debe especificar al menos un permiso requerido.", nameof(permisosRequeridos));
        }

        foreach (var permiso in permisosRequeridos)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(permiso);
        }

        return permisosRequeridos.Any(permiso => TienePermiso(usuario, permiso));
    }

    public static AuthorizationPolicyBuilder RequerirAlgunoDePermisos(
        this AuthorizationPolicyBuilder builder,
        params string[] permisosRequeridos)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(permisosRequeridos);

        if (permisosRequeridos.Length == 0)
        {
            throw new ArgumentException("Debe especificar al menos un permiso requerido.", nameof(permisosRequeridos));
        }

        foreach (var permiso in permisosRequeridos)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(permiso);
        }

        string[] permisosCopia = [.. permisosRequeridos];

        return builder
            .RequireAuthenticatedUser()
            .RequireAssertion(contexto => TieneAlgunoDePermisos(contexto.User, permisosCopia));
    }

    private static IEnumerable<string> ExtraerValores(string? valor)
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
                        .Where(item => !string.IsNullOrWhiteSpace(item))
                        .Select(item => item.Trim().ToLowerInvariant());
                }
            }
            catch (JsonException)
            {
                // Si el claim no es JSON válido, se procesa como lista delimitada.
            }
        }

        return limpio
            .Split(_delimitadoresPermisos, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(item => item.ToLowerInvariant());
    }
}
