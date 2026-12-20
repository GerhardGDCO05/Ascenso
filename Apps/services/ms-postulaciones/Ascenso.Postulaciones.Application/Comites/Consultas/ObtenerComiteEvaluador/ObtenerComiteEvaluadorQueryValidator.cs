using FluentValidation;

namespace Ascenso.Postulaciones.Application.Comites.Consultas.ObtenerComiteEvaluador;

public sealed class ObtenerComiteEvaluadorQueryValidator
    : AbstractValidator<ObtenerComiteEvaluadorQuery>
{
    public ObtenerComiteEvaluadorQueryValidator()
    {
        RuleFor(x => x.ComiteId)
            .NotEmpty()
            .WithErrorCode("VALIDACION_FALLIDA")
            .WithMessage("El identificador del comité evaluador es obligatorio.");
    }
}
