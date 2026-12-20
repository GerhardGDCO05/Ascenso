using System.Security.Claims;

namespace Ascenso.Plataforma.Api.Seguridad;

/// <summary>
/// Propaga temporalmente el <see cref="ClaimsPrincipal"/> de <c>HubCallerContext.User</c>
/// durante la ejecución de un método de SignalR para que <see cref="UsuarioActualJwt"/>
/// no dependa de <see cref="IHttpContextAccessor"/> (que puede ser nulo en conexiones persistentes).
/// </summary>
internal static class ContextoPrincipalSignalR
{
    private static readonly AsyncLocal<ClaimsPrincipal?> _principalActual = new();

    public static ClaimsPrincipal? Actual => _principalActual.Value;

    public static IDisposable Usar(ClaimsPrincipal? principal)
    {
        var anterior = _principalActual.Value;
        _principalActual.Value = principal;
        return new Restaurador(anterior);
    }

    private sealed class Restaurador(ClaimsPrincipal? anterior) : IDisposable
    {
        public void Dispose()
            => _principalActual.Value = anterior;
    }
}
