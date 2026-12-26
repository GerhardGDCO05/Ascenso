using System.Text.RegularExpressions;
using Ascenso.Postulaciones.Application.Postulantes.DTOs;
using FluentValidation;

namespace Ascenso.Postulaciones.Application.Postulantes.Comandos.RegistrarPostulante;

public sealed partial class RegistrarPostulanteCommandValidator : AbstractValidator<RegistrarPostulanteCommand>
{
    private const int LongitudMinimaTelefono = 7;
    private const int LongitudMaximaTelefono = 15;

    [GeneratedRegex(@"^(?:[VEJGP]-?\d{1,3}(?:\.?\d{3}){1,3}|\d{5,12}|[A-Z]{1,3}-?\d{5,12})$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ExpresionDocumentoValido();

    [GeneratedRegex(@"^[^\s@]+@[^\s@]+\.[^\s@]{2,}$", RegexOptions.CultureInvariant)]
    private static partial Regex ExpresionCorreoValido();

    public RegistrarPostulanteCommandValidator()
    {
        RuleFor(x => x.NumeroDocumentoIdentidad)
            .NotEmpty()
            .MinimumLength(5)
            .MaximumLength(30)
            .Must(valor => valor is not null && ExpresionDocumentoValido().IsMatch(valor.Trim()))
            .WithMessage("El número de documento de identidad no tiene un formato válido (ej. V-28451920 o 28451920).");

        RuleFor(x => x.Nombres)
            .NotEmpty()
            .MinimumLength(2)
            .MaximumLength(100)
            .Must(EsNombrePersonaValido)
            .WithMessage("Los nombres solo pueden contener letras, espacios, apóstrofes y guiones.");

        RuleFor(x => x.Apellidos)
            .NotEmpty()
            .MinimumLength(2)
            .MaximumLength(100)
            .Must(EsNombrePersonaValido)
            .WithMessage("Los apellidos solo pueden contener letras, espacios, apóstrofes y guiones.");

        RuleFor(x => x.DatosContacto)
            .NotNull()
            .ChildRules(contacto =>
            {
                contacto.RuleFor(c => c.CorreoElectronico)
                    .NotEmpty()
                    .MaximumLength(254)
                    .EmailAddress()
                    .Must(valor => valor is not null && ExpresionCorreoValido().IsMatch(valor.Trim()))
                    .WithMessage("El correo electrónico no tiene un formato válido.");

                contacto.RuleFor(c => c.Telefono)
                    .NotEmpty()
                    .MaximumLength(30)
                    .Must(EsTelefonoValido)
                    .WithMessage($"El teléfono debe contener solo dígitos (con '+' opcional al inicio) y entre {LongitudMinimaTelefono} y {LongitudMaximaTelefono} dígitos.");
            });

        RuleFor(x => x.UniversidadAliadaId)
            .NotEmpty();

        RuleFor(x => x.CarreraId)
            .NotEmpty();

        RuleFor(x => x.PeriodoAcademicoId)
            .NotEmpty();

        RuleFor(x => x.CondicionAcademica)
            .NotEmpty()
            .Must(valor => PostulanteMapeador.IntentarConvertirCondicionAcademica(valor, out _))
            .WithMessage("La condición académica debe ser ADMITIDO o MATRICULADO.");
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
