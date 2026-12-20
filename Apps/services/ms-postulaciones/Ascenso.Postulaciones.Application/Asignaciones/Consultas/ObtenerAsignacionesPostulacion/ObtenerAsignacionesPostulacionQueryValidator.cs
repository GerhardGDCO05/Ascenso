using FluentValidation;

namespace Ascenso.Postulaciones.Application.Asignaciones.Consultas.ObtenerAsignacionesPostulacion;

public sealed class ObtenerAsignacionesPostulacionQueryValidator
    : AbstractValidator<ObtenerAsignacionesPostulacionQuery>
{
    public ObtenerAsignacionesPostulacionQueryValidator()
    {
        RuleFor(x => x.PostulacionId)
            .NotEmpty()
            .WithErrorCode("VALIDACION_FALLIDA")
            .WithMessage("El identificador de la postulación es obligatorio.");
    }
}
