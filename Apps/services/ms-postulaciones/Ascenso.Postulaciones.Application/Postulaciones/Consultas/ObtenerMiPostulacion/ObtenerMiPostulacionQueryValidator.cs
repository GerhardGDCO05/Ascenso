using FluentValidation;

namespace Ascenso.Postulaciones.Application.Postulaciones.Consultas.ObtenerMiPostulacion;

public sealed class ObtenerMiPostulacionQueryValidator : AbstractValidator<ObtenerMiPostulacionQuery>
{
    public ObtenerMiPostulacionQueryValidator()
    {
        RuleFor(x => x.PostulacionId)
            .NotEmpty()
            .WithMessage("El identificador de la postulación es obligatorio.");
    }
}
