using FluentValidation;

namespace Ascenso.Postulaciones.Application.Borradores.Consultas.ObtenerMiBorrador;

public sealed class ObtenerMiBorradorQueryValidator
    : AbstractValidator<ObtenerMiBorradorQuery>
{
    public ObtenerMiBorradorQueryValidator()
    {
        RuleFor(x => x.BorradorId)
            .NotEmpty()
            .WithErrorCode("BORRADOR_ID_REQUERIDO")
            .WithMessage("El identificador del borrador es obligatorio.");
    }
}
