using Ascenso.Plataforma.Application.Identidad.Comandos.RegistrarUsuarioInterno;
using FluentValidation;

namespace Ascenso.Plataforma.Application.Identidad.Comandos.ActualizarAsignacionesUsuario;

public sealed class ActualizarAsignacionesUsuarioCommandValidator
    : AbstractValidator<ActualizarAsignacionesUsuarioCommand>
{
    public ActualizarAsignacionesUsuarioCommandValidator()
    {
        RuleFor(x => x.UsuarioId)
            .NotEmpty()
            .WithMessage("El identificador del usuario es obligatorio.");

        RuleFor(x => x.Asignaciones)
            .NotNull()
            .WithErrorCode(RegistrarUsuarioInternoCommandValidator.CodigoRolesRequeridos)
            .WithMessage("El usuario debe conservar al menos un rol asignado.")
            .Must(a => a is not null && a.Any(item => !string.IsNullOrWhiteSpace(item.CodigoRol)))
            .WithErrorCode(RegistrarUsuarioInternoCommandValidator.CodigoRolesRequeridos)
            .WithMessage("El usuario debe conservar al menos un rol válido asignado.");

        RuleFor(x => x.VersionEsperada)
            .GreaterThan(0)
            .When(x => x.VersionEsperada.HasValue)
            .WithMessage("La versión esperada debe ser mayor que cero.");
    }
}
