using System.Text.RegularExpressions;
using Ascenso.Plataforma.Domain.Identidad.Entidades;
using FluentValidation;

namespace Ascenso.Plataforma.Application.Identidad.Comandos.RegistrarUsuarioInterno;

public sealed partial class RegistrarUsuarioInternoCommandValidator : AbstractValidator<RegistrarUsuarioInternoCommand>
{
    public const string CodigoRolesRequeridos = "ROLES_REQUERIDOS";
    private const int LongitudMinimaTelefono = 7;
    private const int LongitudMaximaTelefono = 15;

    [GeneratedRegex(@"^[^\s@]+@[^\s@]+\.[^\s@]{2,}$", RegexOptions.CultureInvariant)]
    private static partial Regex ExpresionCorreoValido();

    [GeneratedRegex(@"^(?:[VEJGP]-?\d{1,3}(?:\.?\d{3}){1,3}|\d{5,12}|[A-Z]{1,3}-?\d{5,12})$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ExpresionDocumentoValido();

    public RegistrarUsuarioInternoCommandValidator()
    {
        RuleFor(x => x.Nombres)
            .NotEmpty()
            .WithMessage("Los nombres del usuario son obligatorios.")
            .MinimumLength(2)
            .WithMessage("Los nombres del usuario deben tener al menos 2 caracteres.")
            .MaximumLength(Persona.LongitudMaximaNombres)
            .WithMessage($"Los nombres no pueden exceder {Persona.LongitudMaximaNombres} caracteres.")
            .Must(EsNombrePersonaValido)
            .WithMessage("Los nombres solo pueden contener letras, espacios, apóstrofes y guiones.");

        RuleFor(x => x.Apellidos)
            .NotEmpty()
            .WithMessage("Los apellidos del usuario son obligatorios.")
            .MinimumLength(2)
            .WithMessage("Los apellidos del usuario deben tener al menos 2 caracteres.")
            .MaximumLength(Persona.LongitudMaximaApellidos)
            .WithMessage($"Los apellidos no pueden exceder {Persona.LongitudMaximaApellidos} caracteres.")
            .Must(EsNombrePersonaValido)
            .WithMessage("Los apellidos solo pueden contener letras, espacios, apóstrofes y guiones.");

        RuleFor(x => x.Email)
            .NotEmpty()
            .WithMessage("El correo electrónico es obligatorio.")
            .EmailAddress()
            .WithMessage("El correo electrónico no tiene un formato válido.")
            .Must(valor => valor is not null && ExpresionCorreoValido().IsMatch(valor.Trim()))
            .WithMessage("El correo electrónico no tiene un formato válido.")
            .MaximumLength(Persona.LongitudMaximaEmail)
            .WithMessage($"El correo electrónico no puede exceder {Persona.LongitudMaximaEmail} caracteres.");

        RuleFor(x => x.TipoDocumento)
            .MaximumLength(Persona.LongitudMaximaTipoDocumento)
            .When(x => x.TipoDocumento is not null);

        RuleFor(x => x.NumeroDocumento)
            .MaximumLength(Persona.LongitudMaximaNumeroDocumento)
            .When(x => x.NumeroDocumento is not null);

        RuleFor(x => x.NumeroDocumento)
            .Must(valor => ExpresionDocumentoValido().IsMatch(valor!.Trim()))
            .When(x => !string.IsNullOrWhiteSpace(x.NumeroDocumento))
            .WithMessage("El número de documento no tiene un formato válido (ej. V-28451920, 28451920 o AB123456).");

        RuleFor(x => x.Telefono)
            .MaximumLength(Persona.LongitudMaximaTelefono)
            .When(x => x.Telefono is not null);

        RuleFor(x => x.Telefono)
            .Must(EsTelefonoValido)
            .When(x => !string.IsNullOrWhiteSpace(x.Telefono))
            .WithMessage($"El teléfono debe contener solo dígitos (con '+' opcional al inicio) y entre {LongitudMinimaTelefono} y {LongitudMaximaTelefono} dígitos.");

        RuleFor(x => x.Asignaciones)
            .NotNull()
            .WithErrorCode(CodigoRolesRequeridos)
            .WithMessage("Debe asignar al menos un rol al usuario.")
            .Must(a => a is not null && a.Any(item => !string.IsNullOrWhiteSpace(item.CodigoRol)))
            .WithErrorCode(CodigoRolesRequeridos)
            .WithMessage("Debe asignar al menos un rol válido al usuario.");
    }

    private static bool EsNombrePersonaValido(string? valor)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            return false;
        }

        foreach (var caracter in valor.Trim())
        {
            if (!char.IsLetter(caracter) && !char.IsWhiteSpace(caracter) && caracter is not ('\'' or '-'))
            {
                return false;
            }
        }

        return true;
    }

    private static bool EsTelefonoValido(string? valor)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            return false;
        }

        var texto = valor.Trim();
        var cantidadDigitos = 0;

        for (var i = 0; i < texto.Length; i++)
        {
            var c = texto[i];
            if (c == '+')
            {
                if (i != 0)
                {
                    return false;
                }

                continue;
            }

            if (char.IsDigit(c))
            {
                cantidadDigitos++;
                continue;
            }

            if (c is not (' ' or '-' or '(' or ')' or '.'))
            {
                return false;
            }
        }

        return cantidadDigitos is >= LongitudMinimaTelefono and <= LongitudMaximaTelefono;
    }
}
