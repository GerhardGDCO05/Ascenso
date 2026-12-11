using FluentValidation;

namespace Ascenso.Postulaciones.Application.Evaluaciones.Consultas.ObtenerEvaluacionesPostulacion;

public sealed class ObtenerEvaluacionesPostulacionQueryValidator
    : AbstractValidator<ObtenerEvaluacionesPostulacionQuery>
{
    public ObtenerEvaluacionesPostulacionQueryValidator()
    {
        RuleFor(x => x.PostulacionId)
            .NotEmpty()
            .WithErrorCode("VALIDACION_FALLIDA")
            .WithMessage("El identificador de la postulación es obligatorio.");
    }
}
