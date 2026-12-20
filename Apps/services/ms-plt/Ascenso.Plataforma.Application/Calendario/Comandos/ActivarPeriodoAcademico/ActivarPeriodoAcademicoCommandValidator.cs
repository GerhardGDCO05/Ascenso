using FluentValidation;

namespace Ascenso.Plataforma.Application.Calendario.Comandos.ActivarPeriodoAcademico;

/// <summary>
/// Valida la forma mínima del comando para preservar la prioridad de dominio
/// (confirmación explícita y transiciones inválidas).
/// </summary>
public sealed class ActivarPeriodoAcademicoCommandValidator : AbstractValidator<ActivarPeriodoAcademicoCommand>
{
    public ActivarPeriodoAcademicoCommandValidator()
    {
        RuleFor(x => x.PeriodoAcademicoId)
            .NotEmpty()
            .WithErrorCode("VALIDACION_INVALIDA")
            .WithMessage("El identificador del periodo académico es obligatorio.");

        RuleFor(x => x.VersionEntrante)
            .GreaterThanOrEqualTo(1)
            .WithErrorCode("VALIDACION_INVALIDA")
            .WithMessage("La versión del periodo entrante debe ser mayor o igual a 1.");

        RuleFor(x => x.VersionSaliente)
            .Must(v => !v.HasValue || v.Value >= 1)
            .WithErrorCode("VALIDACION_INVALIDA")
            .WithMessage("La versión del periodo saliente, si se indica, debe ser mayor o igual a 1.");
    }
}
