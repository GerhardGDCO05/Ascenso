using Ascenso.Plataforma.Application.Rbac.Comandos.CrearRol;
using Ascenso.Plataforma.Domain.Rbac.Agregados;
using FluentValidation;

namespace Ascenso.Plataforma.Application.Rbac.Comandos.ActualizarRol;

public sealed class ActualizarRolCommandValidator : AbstractValidator<ActualizarRolCommand>
{
    public ActualizarRolCommandValidator()
    {
        RuleFor(x => x.RolId)
            .NotEmpty()
            .WithMessage("El identificador del rol es obligatorio.");

        RuleFor(x => x.Nombre)
            .NotEmpty()
            .WithMessage("El nombre del rol es obligatorio.")
            .MaximumLength(Rol.LongitudMaximaNombre)
            .WithMessage($"El nombre del rol no puede exceder {Rol.LongitudMaximaNombre} caracteres.");

        RuleFor(x => x.Descripcion)
            .MaximumLength(Rol.LongitudMaximaDescripcion)
            .When(x => x.Descripcion is not null)
            .WithMessage($"La descripción del rol no puede exceder {Rol.LongitudMaximaDescripcion} caracteres.");

        RuleFor(x => x.PermisosCodigos)
            .NotNull()
            .WithErrorCode(CrearRolCommandValidator.CodigoPermisosRequeridos)
            .WithMessage("El rol debe mantener al menos un permiso válido.")
            .Must(codigos => codigos is not null && codigos.Any(c => !string.IsNullOrWhiteSpace(c)))
            .WithErrorCode(CrearRolCommandValidator.CodigoPermisosRequeridos)
            .WithMessage("El rol debe mantener al menos un permiso válido.");

        RuleFor(x => x.VersionEsperada)
            .GreaterThan(0)
            .When(x => x.VersionEsperada.HasValue)
            .WithMessage("La versión esperada debe ser mayor que cero.");
    }
}
