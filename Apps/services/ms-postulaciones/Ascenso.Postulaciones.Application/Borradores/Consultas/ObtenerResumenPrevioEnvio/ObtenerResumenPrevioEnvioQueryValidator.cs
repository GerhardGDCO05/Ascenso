using FluentValidation;

namespace Ascenso.Postulaciones.Application.Borradores.Consultas.ObtenerResumenPrevioEnvio;

public sealed class ObtenerResumenPrevioEnvioQueryValidator : AbstractValidator<ObtenerResumenPrevioEnvioQuery>
{
    public ObtenerResumenPrevioEnvioQueryValidator()
    {
        RuleFor(x => x.BorradorId)
            .NotEmpty()
            .WithMessage("El identificador del borrador es obligatorio.");
    }
}
