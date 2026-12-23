using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Auditoria.Api.Seguridad;

/// <summary>
/// Exige que el token se haya emitido tras completar el segundo factor (TOTP) en Keycloak
/// (<c>RN-PLT-01</c>). Se lee el claim <c>amr</c> (el realm lo emite con <c>totp</c>) o el
/// claim <c>acr</c>, con el mismo criterio que MS-PLT y MS-BEC.
/// </summary>
public sealed class Requiere2FARequirement : IAuthorizationRequirement
{
    public const string CodigoError = "SEGUNDO_FACTOR_REQUERIDO";
}

/// <summary>
/// Evalúa <see cref="Requiere2FARequirement"/> sobre los claims del usuario.
/// </summary>
public sealed class Requiere2FAHandler : AuthorizationHandler<Requiere2FARequirement>
{
    private static readonly string[] _amrAceptados = ["otp", "totp", "mfa"];
    private static readonly string[] _acrAceptados = ["2fa", "aal2", "urn:ascenso:loa:2fa"];

    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, Requiere2FARequirement requirement)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (TieneSegundoFactor(context.User))
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }

    public static bool TieneSegundoFactor(ClaimsPrincipal usuario)
    {
        ArgumentNullException.ThrowIfNull(usuario);

        return usuario.FindAll("amr").SelectMany(c => Valores(c.Value)).Any(v => _amrAceptados.Contains(v, StringComparer.Ordinal))
            || usuario.FindAll("acr").Any(c => _acrAceptados.Contains(c.Value.Trim(), StringComparer.OrdinalIgnoreCase));
    }

    /// <summary>Acepta el claim como arreglo JSON (<c>["pwd","totp"]</c>) o como lista separada.</summary>
    internal static IEnumerable<string> Valores(string? valor)
    {
        var limpio = valor?.Trim() ?? string.Empty;
        if (limpio.StartsWith('['))
        {
            try
            {
                return (JsonSerializer.Deserialize<string[]>(limpio) ?? [])
                    .Where(v => !string.IsNullOrWhiteSpace(v))
                    .Select(v => v.Trim().ToLowerInvariant());
            }
            catch (JsonException)
            {
                // Si no es JSON válido se interpreta como lista separada por comas o espacios.
            }
        }

        return limpio
            .Split([',', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(v => v.ToLowerInvariant());
    }
}

/// <summary>
/// Responde <c>401 SEGUNDO_FACTOR_REQUERIDO</c> cuando lo único que falta es el segundo
/// factor; el resto de los resultados sigue el comportamiento estándar (401/403).
/// </summary>
public sealed class AutorizacionResultadoHandler : IAuthorizationMiddlewareResultHandler
{
    private readonly AuthorizationMiddlewareResultHandler _predeterminado = new();

    public async Task HandleAsync(
        RequestDelegate next,
        HttpContext context,
        AuthorizationPolicy policy,
        PolicyAuthorizationResult authorizeResult)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(authorizeResult);

        var fallos = authorizeResult.AuthorizationFailure?.FailedRequirements.ToList() ?? [];
        if (authorizeResult.Forbidden && fallos.Count > 0 && fallos.TrueForAll(r => r is Requiere2FARequirement))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            var detalle = new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = Requiere2FARequirement.CodigoError,
                Detail = "La operación exige completar el segundo factor de autenticación.",
            };
            detalle.Extensions["codigo"] = Requiere2FARequirement.CodigoError;
            await context.Response.WriteAsJsonAsync(detalle, options: null, contentType: "application/problem+json", cancellationToken: context.RequestAborted);
            return;
        }

        await _predeterminado.HandleAsync(next, context, policy, authorizeResult);
    }
}
