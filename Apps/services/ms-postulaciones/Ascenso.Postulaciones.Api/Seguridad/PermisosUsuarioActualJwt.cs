using Ascenso.Postulaciones.Application.Interfaces;

namespace Ascenso.Postulaciones.Api.Seguridad;

/// <summary>
/// Adaptador que consulta los permisos atómicos PBAC asignados al usuario autenticado actual desde el principal JWT.
/// </summary>
public sealed class PermisosUsuarioActualJwt : IPermisosUsuarioActual
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public PermisosUsuarioActualJwt(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor ?? throw new ArgumentNullException(nameof(httpContextAccessor));
    }

    public bool TienePermiso(string permiso)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(permiso);

        var usuario = _httpContextAccessor.HttpContext?.User;
        if (usuario?.Identity?.IsAuthenticated != true)
        {
            return false;
        }

        return EvaluadorPermisosPbac.TienePermiso(usuario, permiso);
    }
}
