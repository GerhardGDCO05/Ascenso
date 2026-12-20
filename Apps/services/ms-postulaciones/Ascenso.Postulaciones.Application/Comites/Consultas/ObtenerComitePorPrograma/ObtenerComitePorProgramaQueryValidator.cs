using FluentValidation;

namespace Ascenso.Postulaciones.Application.Comites.Consultas.ObtenerComitePorPrograma;

public sealed class ObtenerComitePorProgramaQueryValidator
    : AbstractValidator<ObtenerComitePorProgramaQuery>
{
    public ObtenerComitePorProgramaQueryValidator()
    {
        RuleFor(x => x.ProgramaBecaId)
            .NotEmpty()
            .WithErrorCode("VALIDACION_FALLIDA")
            .WithMessage("El identificador del programa de beca es obligatorio.");

        RuleFor(x => x.ConvocatoriaId)
            .NotEmpty()
            .WithErrorCode("VALIDACION_FALLIDA")
            .WithMessage("El identificador de la convocatoria es obligatorio.");
    }
}
