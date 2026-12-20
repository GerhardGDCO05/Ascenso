using FluentValidation;

namespace Ascenso.Plataforma.Application.Rbac.Comandos.EliminarRol;

public sealed class EliminarRolCommandValidator : AbstractValidator<EliminarRolCommand>
{
    public EliminarRolCommandValidator()
    {
        RuleFor(x => x.RolId)
            .NotEmpty()
            .WithMessage("El identificador del rol es obligatorio.");
    }
}
