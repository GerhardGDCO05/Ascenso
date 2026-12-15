using FluentValidation;

namespace Ascenso.Postulaciones.Application.Postulaciones.Consultas.ObtenerVerificacionElegibilidad;

public sealed class ObtenerVerificacionElegibilidadQueryValidator
    : AbstractValidator<ObtenerVerificacionElegibilidadQuery>
{
    public ObtenerVerificacionElegibilidadQueryValidator()
    {
        RuleFor(q => q.PostulacionId)
            .NotEmpty()
            .WithMessage("El identificador de la postulación es obligatorio.");
    }
}
