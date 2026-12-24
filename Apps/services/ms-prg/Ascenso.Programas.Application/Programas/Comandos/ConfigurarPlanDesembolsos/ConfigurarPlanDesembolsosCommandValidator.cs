using FluentValidation;

namespace Ascenso.Programas.Application.Programas.Comandos.ConfigurarPlanDesembolsos;

public sealed class ConfigurarPlanDesembolsosCommandValidator : AbstractValidator<ConfigurarPlanDesembolsosCommand>
{
    public ConfigurarPlanDesembolsosCommandValidator()
    {
        RuleFor(x => x.ProgramaBecaId)
            .NotEmpty()
            .WithMessage("El identificador del programa de becas es obligatorio.");

        RuleFor(x => x.PeriodoAcademicoId)
            .NotEmpty()
            .WithMessage("El identificador del período académico es obligatorio.");

        RuleFor(x => x.Frecuencia)
            .NotEmpty()
            .Must(valor => string.Equals(valor?.Trim(), "MENSUAL", StringComparison.OrdinalIgnoreCase)
                || string.Equals(valor?.Trim(), "SEMESTRAL", StringComparison.OrdinalIgnoreCase))
            .WithMessage("La frecuencia debe ser MENSUAL o SEMESTRAL.");

        RuleFor(x => x.Destinatario)
            .NotEmpty()
            .Must(valor => string.Equals(valor?.Trim(), "BECARIO", StringComparison.OrdinalIgnoreCase)
                || string.Equals(valor?.Trim(), "INSTITUCION", StringComparison.OrdinalIgnoreCase))
            .WithMessage("El destinatario debe ser BECARIO o INSTITUCION.");

        RuleFor(x => x.FechaInicio)
            .NotEqual(default(DateOnly))
            .WithMessage("La fecha de inicio del plan es obligatoria.");

        RuleFor(x => x.FechaFin)
            .NotEqual(default(DateOnly))
            .GreaterThanOrEqualTo(x => x.FechaInicio)
            .WithMessage("La fecha de fin del plan no puede ser anterior a la fecha de inicio.");

        RuleFor(x => x.Cuotas)
            .NotNull()
            .NotEmpty()
            .WithMessage("El plan de desembolsos debe incluir al menos una cuota.");

        RuleFor(x => x.UsuarioModificacionId)
            .NotEmpty()
            .WithMessage("El identificador del usuario modificador es obligatorio.");
    }
}
