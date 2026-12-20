using Ascenso.Plataforma.Domain.Identidad.Entidades;
using FluentValidation;

namespace Ascenso.Plataforma.Application.Identidad.Comandos.RegistrarUsuarioInterno;

public sealed class RegistrarUsuarioInternoCommandValidator : AbstractValidator<RegistrarUsuarioInternoCommand>
{
    public const string CodigoRolesRequeridos = "ROLES_REQUERIDOS";

    public RegistrarUsuarioInternoCommandValidator()
    {
        RuleFor(x => x.Nombres)
            .NotEmpty()
            .WithMessage("Los nombres del usuario son obligatorios.")
            .MaximumLength(Persona.LongitudMaximaNombres)
            .WithMessage($"Los nombres no pueden exceder {Persona.LongitudMaximaNombres} caracteres.");

        RuleFor(x => x.Apellidos)
            .NotEmpty()
            .WithMessage("Los apellidos del usuario son obligatorios.")
            .MaximumLength(Persona.LongitudMaximaApellidos)
            .WithMessage($"Los apellidos no pueden exceder {Persona.LongitudMaximaApellidos} caracteres.");

        RuleFor(x => x.Email)
            .NotEmpty()
            .WithMessage("El correo electrónico es obligatorio.")
            .EmailAddress()
            .WithMessage("El correo electrónico no tiene un formato válido.")
            .MaximumLength(Persona.LongitudMaximaEmail)
            .WithMessage($"El correo electrónico no puede exceder {Persona.LongitudMaximaEmail} caracteres.");

        RuleFor(x => x.TipoDocumento)
            .MaximumLength(Persona.LongitudMaximaTipoDocumento)
            .When(x => x.TipoDocumento is not null);

        RuleFor(x => x.NumeroDocumento)
            .MaximumLength(Persona.LongitudMaximaNumeroDocumento)
            .When(x => x.NumeroDocumento is not null);

        RuleFor(x => x.Telefono)
            .MaximumLength(Persona.LongitudMaximaTelefono)
            .When(x => x.Telefono is not null);

        RuleFor(x => x.Asignaciones)
            .NotNull()
            .WithErrorCode(CodigoRolesRequeridos)
            .WithMessage("Debe asignar al menos un rol al usuario.")
            .Must(a => a is not null && a.Any(item => !string.IsNullOrWhiteSpace(item.CodigoRol)))
            .WithErrorCode(CodigoRolesRequeridos)
            .WithMessage("Debe asignar al menos un rol válido al usuario.");
    }
}
