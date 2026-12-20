using FluentValidation;

namespace Ascenso.Postulaciones.Application.Convocatorias.Consultas.ObtenerConvocatoriaPublica;

public sealed class ObtenerConvocatoriaPublicaQueryValidator
    : AbstractValidator<ObtenerConvocatoriaPublicaQuery>
{
    public ObtenerConvocatoriaPublicaQueryValidator()
    {
        RuleFor(x => x.ConvocatoriaId)
            .NotEmpty()
            .WithErrorCode("CONVOCATORIA_ID_REQUERIDO")
            .WithMessage("El identificador de la convocatoria es obligatorio.");
    }
}
