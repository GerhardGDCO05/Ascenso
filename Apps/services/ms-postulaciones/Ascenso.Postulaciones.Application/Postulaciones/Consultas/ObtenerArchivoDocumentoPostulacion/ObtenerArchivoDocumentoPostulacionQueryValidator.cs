using FluentValidation;

namespace Ascenso.Postulaciones.Application.Postulaciones.Consultas.ObtenerArchivoDocumentoPostulacion;

public sealed class ObtenerArchivoDocumentoPostulacionQueryValidator
    : AbstractValidator<ObtenerArchivoDocumentoPostulacionQuery>
{
    public ObtenerArchivoDocumentoPostulacionQueryValidator()
    {
        RuleFor(x => x.PostulacionId)
            .NotEmpty()
            .WithMessage("El identificador de la postulación es obligatorio.");

        RuleFor(x => x.DocumentoRequeridoId)
            .NotEmpty()
            .WithMessage("El identificador del documento requerido es obligatorio.");

        RuleFor(x => x.Version)
            .GreaterThan(0)
            .When(x => x.Version.HasValue)
            .WithMessage("El número de versión debe ser mayor que cero.");
    }
}
