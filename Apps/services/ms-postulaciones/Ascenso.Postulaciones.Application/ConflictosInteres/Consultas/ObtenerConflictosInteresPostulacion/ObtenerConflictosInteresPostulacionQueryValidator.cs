using FluentValidation;

namespace Ascenso.Postulaciones.Application.ConflictosInteres.Consultas.ObtenerConflictosInteresPostulacion;

public sealed class ObtenerConflictosInteresPostulacionQueryValidator
    : AbstractValidator<ObtenerConflictosInteresPostulacionQuery>
{
    public const string CodigoValidacionFallida = "VALIDACION_FALLIDA";

    public ObtenerConflictosInteresPostulacionQueryValidator()
    {
        RuleFor(x => x.PostulacionId)
            .NotEmpty()
            .WithErrorCode(CodigoValidacionFallida)
            .WithMessage("El identificador de la postulación es obligatorio.");
    }
}
