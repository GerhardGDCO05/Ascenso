using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Ascenso.Auditoria.IntegrationTests.Api;

/// <summary>
/// Esquema de autenticación para pruebas: toma el usuario, los roles y los permisos
/// de cabeceras HTTP (<c>X-Amr</c> simula el claim de segundo factor). Sin la cabecera <c>X-Usuario</c> la petición no se autentica.
/// </summary>
public sealed class AutenticacionDePrueba : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public const string Esquema = "Prueba";
    public const string CabeceraUsuario = "X-Usuario";
    public const string CabeceraRoles = "X-Roles";
    public const string CabeceraPermisos = "X-Permisos";
    public const string CabeceraPostulante = "X-Postulante";
    public const string CabeceraAmr = "X-Amr";

    public AutenticacionDePrueba(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder)
        : base(options, logger, encoder)
    {
    }

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(CabeceraUsuario, out var usuario))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var claims = new List<Claim> { new("sub", usuario.ToString()), new("preferred_username", "usuario.prueba") };
        claims.AddRange(Separar(CabeceraRoles).Select(rol => new Claim("roles", rol)));
        claims.AddRange(Separar("X-Programas").Select(id => new Claim("programa_ids", id)));
        claims.AddRange(Separar(CabeceraPermisos).Select(permiso => new Claim("permissions", permiso)));
        if (Request.Headers.TryGetValue(CabeceraPostulante, out var postulante))
        {
            claims.Add(new Claim("postulante_id", postulante.ToString()));
        }

        if (Request.Headers.TryGetValue(CabeceraAmr, out var amr))
        {
            claims.Add(new Claim("amr", amr.ToString()));
        }

        var identidad = new ClaimsIdentity(claims, Esquema, "preferred_username", "roles");
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identidad), Esquema)));
    }

    private string[] Separar(string cabecera)
        => Request.Headers.TryGetValue(cabecera, out var valor)
            ? valor.ToString().Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            : [];
}
