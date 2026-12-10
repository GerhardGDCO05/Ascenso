using Ascenso.Postulaciones.Domain.Enums;
using FluentValidation;

namespace Ascenso.Postulaciones.Application.Comites.Comandos.AgregarMiembroComite;

public sealed class AgregarMiembroComiteCommandValidator : AbstractValidator<AgregarMiembroComiteCommand>
{
    public AgregarMiembroComiteCommandValidator()
    {
        RuleFor(x => x.ComiteId)
            .NotEmpty()
            .WithErrorCode("VALIDACION_FALLIDA")
            .WithMessage("El identificador del comité evaluador es obligatorio.");

        RuleFor(x => x.UsuarioEvaluadorId)
            .NotEmpty()
            .WithErrorCode("VALIDACION_FALLIDA")
            .WithMessage("El identificador del usuario evaluador es obligatorio.");

        RuleFor(x => x.Tipo)
            .NotEmpty()
            .WithErrorCode("VALIDACION_FALLIDA")
            .WithMessage("El tipo de evaluador es obligatorio.")
            .Must(EsTipoValido)
            .WithErrorCode("VALIDACION_FALLIDA")
            .WithMessage("El tipo de evaluador debe ser INTERNO o EXTERNO.")
            .When(x => !string.IsNullOrWhiteSpace(x.Tipo), ApplyConditionTo.CurrentValidator);
    }

    private static bool EsTipoValido(string tipo)
    {
        try
        {
            _ = CodigoEnum.DesdeCodigo<TipoEvaluador>(tipo);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
