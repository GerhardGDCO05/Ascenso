using FluentValidation;

namespace Ascenso.Postulaciones.Application.ConflictosInteres.Comandos.AsignarDelegadoConflictoInteres;

public sealed class AsignarDelegadoConflictoInteresCommandValidator
    : AbstractValidator<AsignarDelegadoConflictoInteresCommand>
{
    public const string CodigoValidacionFallida = "VALIDACION_FALLIDA";

    public AsignarDelegadoConflictoInteresCommandValidator()
    {
        RuleFor(x => x.PostulacionId)
            .NotEmpty()
            .WithErrorCode(CodigoValidacionFallida)
            .WithMessage("El identificador de la postulación es obligatorio.");

        RuleFor(x => x.ConflictoInteresId)
            .NotEmpty()
            .WithErrorCode(CodigoValidacionFallida)
            .WithMessage("El identificador del conflicto de interés es obligatorio.");

        RuleFor(x => x.UsuarioDelegadoId)
            .NotEmpty()
            .WithErrorCode(CodigoValidacionFallida)
            .WithMessage("El identificador del usuario delegado es obligatorio.");

        RuleFor(x => x.TipoDelegado)
            .IsInEnum()
            .WithErrorCode(CodigoValidacionFallida)
            .WithMessage("El tipo de delegado indicado no es válido.");
    }
}
