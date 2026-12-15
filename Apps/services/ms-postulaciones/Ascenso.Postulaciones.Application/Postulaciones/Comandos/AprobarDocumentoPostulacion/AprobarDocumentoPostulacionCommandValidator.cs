using FluentValidation;

namespace Ascenso.Postulaciones.Application.Postulaciones.Comandos.AprobarDocumentoPostulacion;

public sealed class AprobarDocumentoPostulacionCommandValidator
    : AbstractValidator<AprobarDocumentoPostulacionCommand>
{
    public AprobarDocumentoPostulacionCommandValidator()
    {
        RuleFor(x => x.PostulacionId)
            .NotEmpty()
            .WithMessage("El identificador de la postulación es obligatorio.");

        RuleFor(x => x.DocumentoRequeridoId)
            .NotEmpty()
            .WithMessage("El identificador del documento requerido es obligatorio.");
    }
}
