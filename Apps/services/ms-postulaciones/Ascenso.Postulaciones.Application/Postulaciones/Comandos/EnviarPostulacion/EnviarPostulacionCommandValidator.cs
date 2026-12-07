using FluentValidation;

namespace Ascenso.Postulaciones.Application.Postulaciones.Comandos.EnviarPostulacion;

public sealed class EnviarPostulacionCommandValidator : AbstractValidator<EnviarPostulacionCommand>
{
    public EnviarPostulacionCommandValidator()
    {
        RuleFor(x => x.BorradorId)
            .NotEmpty()
            .WithMessage("El identificador del borrador es obligatorio.");
    }
}
