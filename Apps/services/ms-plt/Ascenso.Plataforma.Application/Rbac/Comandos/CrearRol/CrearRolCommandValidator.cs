using Ascenso.Plataforma.Domain.Rbac.Agregados;
using FluentValidation;

namespace Ascenso.Plataforma.Application.Rbac.Comandos.CrearRol;

public sealed class CrearRolCommandValidator : AbstractValidator<CrearRolCommand>
{
    public const string CodigoPermisosRequeridos = "PERMISOS_REQUERIDOS";

    public CrearRolCommandValidator()
    {
        RuleFor(x => x.Nombre)
            .NotEmpty()
            .WithMessage("El nombre del rol es obligatorio.")
            .MaximumLength(Rol.LongitudMaximaNombre)
            .WithMessage($"El nombre del rol no puede exceder {Rol.LongitudMaximaNombre} caracteres.");

        RuleFor(x => x.Codigo)
            .MaximumLength(Rol.LongitudMaximaCodigo)
            .When(x => !string.IsNullOrWhiteSpace(x.Codigo))
            .WithMessage($"El código del rol no puede exceder {Rol.LongitudMaximaCodigo} caracteres.");

        RuleFor(x => x.Descripcion)
            .MaximumLength(Rol.LongitudMaximaDescripcion)
            .When(x => x.Descripcion is not null)
            .WithMessage($"La descripción del rol no puede exceder {Rol.LongitudMaximaDescripcion} caracteres.");

        RuleFor(x => x.PermisosCodigos)
            .NotNull()
            .WithErrorCode(CodigoPermisosRequeridos)
            .WithMessage("Debe seleccionar al menos un permiso para crear el rol.")
            .Must(codigos => codigos is not null && codigos.Any(c => !string.IsNullOrWhiteSpace(c)))
            .WithErrorCode(CodigoPermisosRequeridos)
            .WithMessage("Debe seleccionar al menos un permiso válido para crear el rol.");
    }
}
