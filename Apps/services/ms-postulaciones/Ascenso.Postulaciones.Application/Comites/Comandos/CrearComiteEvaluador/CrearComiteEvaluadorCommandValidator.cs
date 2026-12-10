using Ascenso.Postulaciones.Domain.Comites.Agregados;
using FluentValidation;

namespace Ascenso.Postulaciones.Application.Comites.Comandos.CrearComiteEvaluador;

public sealed class CrearComiteEvaluadorCommandValidator : AbstractValidator<CrearComiteEvaluadorCommand>
{
    public CrearComiteEvaluadorCommandValidator()
    {
        RuleFor(x => x.ProgramaBecaId)
            .NotEmpty()
            .WithErrorCode("VALIDACION_FALLIDA")
            .WithMessage("El identificador del programa de beca es obligatorio.");

        RuleFor(x => x.ConvocatoriaId)
            .NotEmpty()
            .WithErrorCode("VALIDACION_FALLIDA")
            .WithMessage("El identificador de la convocatoria es obligatorio.");

        RuleFor(x => x.JefaturaUsuarioId)
            .NotEmpty()
            .WithErrorCode("VALIDACION_FALLIDA")
            .WithMessage("El identificador de la jefatura del comité es obligatorio.");

        RuleFor(x => x.Nombre)
            .NotEmpty()
            .WithErrorCode("VALIDACION_FALLIDA")
            .WithMessage("El nombre del comité evaluador es obligatorio.")
            .Must(nombre => nombre.Trim().Length <= ComiteEvaluador.LongitudMaximaNombre)
            .WithErrorCode("VALIDACION_FALLIDA")
            .WithMessage($"El nombre del comité evaluador no puede superar los {ComiteEvaluador.LongitudMaximaNombre} caracteres.")
            .When(x => !string.IsNullOrWhiteSpace(x.Nombre), ApplyConditionTo.CurrentValidator);
    }
}
