using FluentValidation;

namespace Ascenso.Postulaciones.Application.Borradores.Comandos.DescartarBorrador;

public sealed class DescartarBorradorCommandValidator : AbstractValidator<DescartarBorradorCommand>
{
    public DescartarBorradorCommandValidator()
    {
        RuleFor(x => x.BorradorId)
            .NotEmpty();
    }
}
