using FluentValidation;

namespace Ascenso.Postulaciones.Application.Borradores.Comandos.IniciarORetomarBorrador;

public sealed class IniciarORetomarBorradorCommandValidator
    : AbstractValidator<IniciarORetomarBorradorCommand>
{
    public IniciarORetomarBorradorCommandValidator()
    {
        RuleFor(x => x.ConvocatoriaId)
            .NotEmpty()
            .WithErrorCode("CONVOCATORIA_ID_REQUERIDO")
            .WithMessage("El identificador de la convocatoria es obligatorio.");
    }
}
