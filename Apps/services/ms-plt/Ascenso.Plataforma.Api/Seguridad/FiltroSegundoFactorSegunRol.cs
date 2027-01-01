using System.Security.Claims;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Rbac.Servicios;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Ascenso.Plataforma.Api.Seguridad;

/// <summary>
/// Exige segundo factor (2FA/TOTP) solo cuando el usuario tiene algún rol con 2FA obligatorio (RN-PLT-01).
/// Los usuarios que solo tienen roles externos (<c>POSTULANTE</c>, <c>BECARIO</c>, <c>ENLACE_UNIVERSIDAD</c>)
/// quedan exentos: el PRD no les exige 2FA y necesitan su bandeja de avisos (RF-29 / RF-30).
/// Un usuario sin roles se trata como interno y se le exige 2FA (fallo cerrado).
/// </summary>
public sealed class FiltroSegundoFactorSegunRol : IAsyncActionFilter
{
    private readonly OpcionesSeguridadPlataforma _opcionesSeguridad;

    public FiltroSegundoFactorSegunRol(OpcionesSeguridadPlataforma opcionesSeguridad)
    {
        ArgumentNullException.ThrowIfNull(opcionesSeguridad);
        _opcionesSeguridad = opcionesSeguridad;
    }

    public Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        var usuario = context.HttpContext.User;
        if (_opcionesSeguridad.Validar2Fa
            && RequiereSegundoFactor(usuario, _opcionesSeguridad.RolMarca2Fa)
            && !VerificadorSegundoFactorJwt.TieneSegundoFactorActivo(usuario))
        {
            throw new SegundoFactorRequeridoException();
        }

        return next();
    }

    public static bool RequiereSegundoFactor(
        ClaimsPrincipal usuario,
        string? rolMarca2Fa = null)
    {
        ArgumentNullException.ThrowIfNull(usuario);

        var roles = usuario.FindAll("roles")
            .Concat(usuario.FindAll(ClaimTypes.Role))
            .SelectMany(claim => VerificadorSegundoFactorJwt.ExtraerValores(claim.Value))
            .ToArray();

        var marca2Fa = string.IsNullOrWhiteSpace(rolMarca2Fa)
            ? OpcionesSeguridadPlataforma.RolMarca2FaPorDefecto
            : rolMarca2Fa.Trim();

        return roles.Length == 0
            || roles.Any(rol =>
                CatalogoRbacSistema.EsRolCon2FaObligatorio(rol)
                || string.Equals(rol, marca2Fa, StringComparison.OrdinalIgnoreCase));
    }
}
