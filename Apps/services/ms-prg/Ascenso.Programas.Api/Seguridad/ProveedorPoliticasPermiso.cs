using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace Ascenso.Programas.Api.Seguridad;

/// <summary>
/// Proveedor dinámico de políticas: resuelve primero las políticas nombradas y,
/// si no existe, construye una política PBAC para los permisos <c>convocatorias:*</c>,
/// <c>programas:*</c> y <c>universidades:*</c>.
/// </summary>
public sealed class ProveedorPoliticasPermiso : IAuthorizationPolicyProvider
{
    private readonly DefaultAuthorizationPolicyProvider _proveedorPredeterminado;

    public ProveedorPoliticasPermiso(IOptions<AuthorizationOptions> opciones)
    {
        ArgumentNullException.ThrowIfNull(opciones);
        _proveedorPredeterminado = new DefaultAuthorizationPolicyProvider(opciones);
    }

    public Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        if (!EsPoliticaPbac(policyName))
        {
            return _proveedorPredeterminado.GetPolicyAsync(policyName);
        }

        var politica = new AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser()
            .AddRequirements(new RequisitoPermiso(policyName))
            .Build();

        return Task.FromResult<AuthorizationPolicy?>(politica);
    }

    internal static bool EsPoliticaPbac(string? policyName)
        => PermisosConvocatoria.EsPoliticaConvocatoria(policyName)
            || PermisosPrograma.EsPoliticaPrograma(policyName)
            || PermisosUniversidad.EsPoliticaUniversidad(policyName);

    public Task<AuthorizationPolicy> GetDefaultPolicyAsync()
        => _proveedorPredeterminado.GetDefaultPolicyAsync();

    public Task<AuthorizationPolicy?> GetFallbackPolicyAsync()
        => _proveedorPredeterminado.GetFallbackPolicyAsync();
}
