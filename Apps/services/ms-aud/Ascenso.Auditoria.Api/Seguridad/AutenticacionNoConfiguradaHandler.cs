using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace Ascenso.Auditoria.Api.Seguridad;

/// <summary>
/// Esquema usado cuando no hay <c>Keycloak:Authority</c>: nunca autentica, así que
/// las rutas protegidas responden <c>401</c> en lugar de quedar abiertas.
/// </summary>
public sealed class AutenticacionNoConfiguradaHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public const string Esquema = "NoConfigurada";

    public AutenticacionNoConfiguradaHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder)
        : base(options, logger, encoder)
    {
    }

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        => Task.FromResult(AuthenticateResult.NoResult());
}
