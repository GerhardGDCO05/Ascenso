using Ascenso.Plataforma.Domain.Identidad.Agregados;
using FluentValidation;

namespace Ascenso.Plataforma.Application.Identidad.Comandos.DesactivarUsuarioInterno;

public sealed class DesactivarUsuarioInternoCommandValidator : AbstractValidator<DesactivarUsuarioInternoCommand>
{
    public DesactivarUsuarioInternoCommandValidator()
    {
        RuleFor(x => x.UsuarioId)
            .NotEmpty()
            .WithMessage("El identificador del usuario es obligatorio.");

        RuleFor(x => x.Motivo)
            .MaximumLength(Usuario.LongitudMaximaMotivoDesactivacion)
            .When(x => x.Motivo is not null);

        RuleFor(x => x.VersionEsperada)
            .GreaterThan(0)
            .When(x => x.VersionEsperada.HasValue)
            .WithMessage("La versión esperada debe ser mayor que cero.");
    }
}
