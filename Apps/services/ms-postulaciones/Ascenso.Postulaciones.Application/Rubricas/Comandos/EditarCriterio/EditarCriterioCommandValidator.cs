using FluentValidation;

namespace Ascenso.Postulaciones.Application.Rubricas.Comandos.EditarCriterio;

public sealed class EditarCriterioCommandValidator : AbstractValidator<EditarCriterioCommand>
{
    public EditarCriterioCommandValidator()
    {
        RuleFor(x => x.RubricaId)
            .NotEmpty()
            .WithErrorCode(ReglasValidacionRubricas.CodigoErrorValidacion)
            .WithMessage("El identificador de la rúbrica de evaluación es obligatorio.");

        RuleFor(x => x.CriterioId)
            .NotEmpty()
            .WithErrorCode(ReglasValidacionRubricas.CodigoErrorValidacion)
            .WithMessage("El identificador del criterio de evaluación es obligatorio.");

        ReglasValidacionRubricas.AplicarReglasCriterio(
            this,
            x => x.Nombre,
            x => x.Descripcion,
            x => x.PesoPorcentual,
            x => x.PuntajeMinimo,
            x => x.PuntajeMaximo,
            x => x.PuntajeMinimo);
    }
}
