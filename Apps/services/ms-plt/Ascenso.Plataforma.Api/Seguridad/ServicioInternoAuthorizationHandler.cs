using Microsoft.AspNetCore.Authorization;

namespace Ascenso.Plataforma.Api.Seguridad;

/// <summary>
/// Requisito de autorización para contratos internos S2S de MS-PLT.
/// </summary>
public sealed class ServicioInternoRequirement : IAuthorizationRequirement
{
}

/// <summary>
/// Evalúa la política <see cref="PoliticasPermisosPlataforma.ServicioInterno"/> en modo fail-closed usando
/// <see cref="OpcionesSeguridadPlataforma"/>. Exige autenticación y que <c>client_id</c>/<c>azp</c> figure en
/// <c>ClientesInternosPermitidos</c>. El bypass <c>ExigirAutenticacionContratosInternos = false</c> solo surte
/// efecto en <c>Development</c> o <c>Testing</c>.
/// </summary>
public sealed class ServicioInternoAuthorizationHandler : AuthorizationHandler<ServicioInternoRequirement>
{
    private readonly OpcionesSeguridadPlataforma _opcionesSeguridad;
    private readonly IHostEnvironment _environment;

    public ServicioInternoAuthorizationHandler(
        OpcionesSeguridadPlataforma opcionesSeguridad,
        IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(opcionesSeguridad);
        ArgumentNullException.ThrowIfNull(environment);
        _opcionesSeguridad = opcionesSeguridad;
        _environment = environment;
    }

    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        ServicioInternoRequirement requirement)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(requirement);

        var permiteBypassEntorno = _environment.IsDevelopment() || _environment.IsEnvironment("Testing");
        if (!_opcionesSeguridad.ExigirAutenticacionContratosInternos && permiteBypassEntorno)
        {
            context.Succeed(requirement);
            return Task.CompletedTask;
        }

        if (context.User.Identity?.IsAuthenticated != true)
        {
            return Task.CompletedTask;
        }

        if (PoliticasPermisosPlataforma.EsClienteInternoPermitido(
            context.User,
            _opcionesSeguridad.ClientesInternosPermitidos))
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}
