using Ascenso.Plataforma.Domain.Excepciones;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Ascenso.Plataforma.Api.Seguridad;

/// <summary>
/// Verifica que el usuario autenticado posea un segundo factor (2FA/TOTP) activo en su token
/// cuando la configuración de seguridad exige 2FA (RN-PLT-01).
/// </summary>
public sealed class FiltroSegundoFactorRequerido : IAsyncActionFilter
{
    private readonly OpcionesSeguridadPlataforma _opcionesSeguridad;

    public FiltroSegundoFactorRequerido(OpcionesSeguridadPlataforma opcionesSeguridad)
    {
        ArgumentNullException.ThrowIfNull(opcionesSeguridad);
        _opcionesSeguridad = opcionesSeguridad;
    }

    public Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        if (_opcionesSeguridad.Validar2Fa
            && !VerificadorSegundoFactorJwt.TieneSegundoFactorActivo(context.HttpContext.User))
        {
            throw new SegundoFactorRequeridoException();
        }

        return next();
    }
}
