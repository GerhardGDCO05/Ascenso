using Ascenso.Plataforma.Domain.Comunicaciones.Agregados;
using Ascenso.Plataforma.Domain.Excepciones;
using FluentValidation;

namespace Ascenso.Plataforma.Application.Comunicaciones.Comandos.ConfigurarRecordatoriosComite;

public sealed class ConfigurarRecordatoriosComiteCommandValidator : AbstractValidator<ConfigurarRecordatoriosComiteCommand>
{
    public ConfigurarRecordatoriosComiteCommandValidator()
    {
        RuleFor(x => x.ProgramaBecaId)
            .NotEmpty()
            .WithErrorCode("PROGRAMA_INVALIDO")
            .WithMessage("El identificador del programa es obligatorio.");

        RuleFor(x => x.DiasAnticipacion)
            .NotNull()
            .WithErrorCode(DiasAnticipacionInvalidosException.CodigoError)
            .WithMessage("Debe especificar los días de anticipación.")
            .Must(dias => dias is { Count: > 0 })
            .WithErrorCode(DiasAnticipacionInvalidosException.CodigoError)
            .WithMessage("Debe indicar al menos un día de anticipación entre 1 y 30.")
            .Must(dias => dias is null || dias.All(d => d is >= ConfiguracionRecordatorio.DiasMinimo and <= ConfiguracionRecordatorio.DiasMaximo))
            .WithErrorCode(DiasAnticipacionInvalidosException.CodigoError)
            .WithMessage($"Cada día de anticipación debe estar entre {ConfiguracionRecordatorio.DiasMinimo} y {ConfiguracionRecordatorio.DiasMaximo}.")
            .Must(dias => dias is null || dias.Distinct().Count() == dias.Count)
            .WithErrorCode(DiasAnticipacionInvalidosException.CodigoError)
            .WithMessage("Los días de anticipación no pueden contener duplicados.");
    }
}
