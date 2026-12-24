using FluentValidation;

namespace Ascenso.Programas.Application.Programas.Comandos.ConfigurarCalendarioAcademico;

public sealed class ConfigurarCalendarioAcademicoCommandValidator : AbstractValidator<ConfigurarCalendarioAcademicoCommand>
{
    public ConfigurarCalendarioAcademicoCommandValidator()
    {
        RuleFor(x => x.ProgramaBecaId)
            .NotEmpty()
            .WithMessage("El identificador del programa de becas es obligatorio.");

        RuleFor(x => x.PeriodoAcademicoId)
            .NotEmpty()
            .WithMessage("El identificador del período académico es obligatorio.");

        RuleFor(x => x.FechaLimiteReporteAcademico)
            .NotEqual(default(DateOnly))
            .WithMessage("La fecha límite de reporte académico es obligatoria.");

        RuleFor(x => x)
            .Must(x => x.VentanaRenovacionInicio.HasValue == x.VentanaRenovacionFin.HasValue)
            .WithMessage("Debe especificar tanto el inicio como el fin de la ventana de renovación, o omitir ambos.");

        When(x => x.VentanaRenovacionInicio.HasValue && x.VentanaRenovacionFin.HasValue, () =>
        {
            RuleFor(x => x.VentanaRenovacionFin!.Value)
                .GreaterThanOrEqualTo(x => x.VentanaRenovacionInicio!.Value)
                .WithMessage("La fecha de fin de la ventana de renovación no puede ser anterior a la fecha de inicio.");
        });

        When(x => x.PeriodoSiguienteId.HasValue, () =>
        {
            RuleFor(x => x.PeriodoSiguienteId!.Value)
                .NotEmpty()
                .NotEqual(x => x.PeriodoAcademicoId)
                .WithMessage("El período siguiente debe ser un identificador válido y distinto al período actual.");
        });

        RuleFor(x => x.UsuarioModificacionId)
            .NotEmpty()
            .WithMessage("El identificador del usuario modificador es obligatorio.");
    }
}
