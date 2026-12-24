using Microsoft.AspNetCore.Authorization;

namespace Ascenso.Plataforma.Api.Seguridad;

/// <summary>
/// Requisito de autorización para contratos internos S2S de MS-PLT.
/// </summary>
public sealed class ServicioInternoRequirement : IAuthorizationRequirement
{
}

/// <summary>
/// Evalúa la política <see cref="PoliticasPermisosPlataforma.ServicioInterno"/> usando
/// <see cref="OpcionesSeguridadPlataforma"/>. Si <c>ClientesInternosPermitidos</c> está vacío,
/// acepta cualquier Bearer JWT autenticado; si tiene entradas, valida <c>client_id</c> o <c>azp</c>.
/// </summary>
public sealed class ServicioInternoAuthorizationHandler : AuthorizationHandler<ServicioInternoRequirement>
{
    private readonly OpcionesSeguridadPlataforma _opcionesSeguridad;

    public ServicioInternoAuthorizationHandler(OpcionesSeguridadPlataforma opcionesSeguridad)
    {
        ArgumentNullException.ThrowIfNull(opcionesSeguridad);
        _opcionesSeguridad = opcionesSeguridad;
    }

    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        ServicioInternoRequirement requirement)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(requirement);

        if (!_opcionesSeguridad.ExigirAutenticacionContratosInternos)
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
