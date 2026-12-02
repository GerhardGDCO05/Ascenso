using FluentValidation;

namespace Ascenso.Postulaciones.Application.Rubricas.Comandos.AgregarCriterio;

public sealed class AgregarCriterioCommandValidator : AbstractValidator<AgregarCriterioCommand>
{
    public AgregarCriterioCommandValidator()
    {
        RuleFor(x => x.RubricaId)
            .NotEmpty()
            .WithErrorCode(ReglasValidacionRubricas.CodigoErrorValidacion)
            .WithMessage("El identificador de la rúbrica de evaluación es obligatorio.");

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
