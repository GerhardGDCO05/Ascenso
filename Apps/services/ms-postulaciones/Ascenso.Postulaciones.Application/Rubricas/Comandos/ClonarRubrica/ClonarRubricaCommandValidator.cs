using Ascenso.Postulaciones.Domain.Rubricas.Agregados;
using FluentValidation;

namespace Ascenso.Postulaciones.Application.Rubricas.Comandos.ClonarRubrica;

public sealed class ClonarRubricaCommandValidator : AbstractValidator<ClonarRubricaCommand>
{
    public const string CodigoErrorValidacion = "VALIDACION_FALLIDA";

    public ClonarRubricaCommandValidator()
    {
        RuleFor(x => x.RubricaOrigenId)
            .NotEmpty()
            .WithErrorCode(CodigoErrorValidacion)
            .WithMessage("El identificador de la rúbrica origen es obligatorio.");

        RuleFor(x => x.ConvocatoriaDestinoId)
            .NotEmpty()
            .WithErrorCode(CodigoErrorValidacion)
            .WithMessage("El identificador de la convocatoria destino es obligatorio.");

        RuleFor(x => x.ProgramaBecaDestinoId)
            .Must(programaId => !programaId.HasValue || programaId.Value != Guid.Empty)
            .WithErrorCode(CodigoErrorValidacion)
            .WithMessage("El identificador del programa de beca destino no puede ser vacío.");

        When(x => x.Nombre is not null, () =>
        {
            RuleFor(x => x.Nombre)
                .NotEmpty()
                .WithErrorCode(CodigoErrorValidacion)
                .WithMessage("El nombre personalizado de la rúbrica de evaluación no puede estar vacío.")
                .Must(nombre => string.IsNullOrWhiteSpace(nombre)
                    || nombre.Trim().Length <= RubricaEvaluacion.LongitudMaximaNombre)
                .WithErrorCode(CodigoErrorValidacion)
                .WithMessage($"El nombre de la rúbrica de evaluación no puede superar los {RubricaEvaluacion.LongitudMaximaNombre} caracteres.");
        });
    }
}
