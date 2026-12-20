using FluentValidation;

namespace Ascenso.Plataforma.Application.Identidad.Comandos.ActivarUsuarioInterno;

public sealed class ActivarUsuarioInternoCommandValidator : AbstractValidator<ActivarUsuarioInternoCommand>
{
    public ActivarUsuarioInternoCommandValidator()
    {
        RuleFor(x => x.UsuarioId)
            .NotEmpty()
            .WithMessage("El identificador del usuario es obligatorio.");

        RuleFor(x => x.VersionEsperada)
            .GreaterThan(0)
            .When(x => x.VersionEsperada.HasValue)
            .WithMessage("La versión esperada debe ser mayor que cero.");
    }
}
