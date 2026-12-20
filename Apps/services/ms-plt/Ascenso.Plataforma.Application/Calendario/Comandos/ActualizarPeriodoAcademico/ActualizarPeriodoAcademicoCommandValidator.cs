using FluentValidation;

namespace Ascenso.Plataforma.Application.Calendario.Comandos.ActualizarPeriodoAcademico;

/// <summary>
/// Valida solo la identidad mínima y la versión esperada para preservar la prioridad
/// de las reglas de dominio (p. ej. 409 PERIODO_INMUTABLE sobre 400).
/// </summary>
public sealed class ActualizarPeriodoAcademicoCommandValidator : AbstractValidator<ActualizarPeriodoAcademicoCommand>
{
    public ActualizarPeriodoAcademicoCommandValidator()
    {
        RuleFor(x => x.PeriodoAcademicoId)
            .NotEmpty()
            .WithErrorCode("VALIDACION_INVALIDA")
            .WithMessage("El identificador del periodo académico es obligatorio.");

        RuleFor(x => x.Version)
            .GreaterThanOrEqualTo(1)
            .WithErrorCode("VALIDACION_INVALIDA")
            .WithMessage("La versión del periodo académico debe ser mayor o igual a 1.");
    }
}
