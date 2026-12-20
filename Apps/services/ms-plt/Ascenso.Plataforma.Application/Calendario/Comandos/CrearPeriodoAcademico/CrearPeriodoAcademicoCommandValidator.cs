using Ascenso.Plataforma.Domain.Calendario.Agregados;
using FluentValidation;

namespace Ascenso.Plataforma.Application.Calendario.Comandos.CrearPeriodoAcademico;

public sealed class CrearPeriodoAcademicoCommandValidator : AbstractValidator<CrearPeriodoAcademicoCommand>
{
    public CrearPeriodoAcademicoCommandValidator()
    {
        RuleFor(x => x.Codigo)
            .NotEmpty()
            .WithErrorCode("VALIDACION_INVALIDA")
            .WithMessage("El código del periodo académico es obligatorio.")
            .Must(codigo => codigo is null || codigo.Trim().Length <= PeriodoAcademico.LongitudMaximaCodigo)
            .WithErrorCode("VALIDACION_INVALIDA")
            .WithMessage($"El código del periodo académico no puede superar {PeriodoAcademico.LongitudMaximaCodigo} caracteres.");

        RuleFor(x => x.Nombre)
            .NotEmpty()
            .WithErrorCode("VALIDACION_INVALIDA")
            .WithMessage("El nombre del periodo académico es obligatorio.")
            .Must(nombre => nombre is null || nombre.Trim().Length <= PeriodoAcademico.LongitudMaximaNombre)
            .WithErrorCode("VALIDACION_INVALIDA")
            .WithMessage($"El nombre del periodo académico no puede superar {PeriodoAcademico.LongitudMaximaNombre} caracteres.");

        RuleFor(x => x.OrdenSecuencia)
            .GreaterThanOrEqualTo(1)
            .WithErrorCode("VALIDACION_INVALIDA")
            .WithMessage("El orden de secuencia del periodo académico debe ser un entero positivo mayor o igual a 1.");
    }
}
