using FluentValidation;

namespace Ascenso.Postulaciones.Application.Postulaciones.Comandos.SubsanarDocumentoPostulacion;

public sealed class SubsanarDocumentoPostulacionCommandValidator
    : AbstractValidator<SubsanarDocumentoPostulacionCommand>
{
    public SubsanarDocumentoPostulacionCommandValidator()
    {
        RuleFor(x => x.PostulacionId)
            .NotEmpty()
            .WithMessage("El identificador de la postulación es obligatorio.");

        RuleFor(x => x.DocumentoRequeridoId)
            .NotEmpty()
            .WithMessage("El identificador del documento requerido es obligatorio.");

        RuleFor(x => x.NombreArchivoOriginal)
            .NotEmpty()
            .MaximumLength(255)
            .WithMessage("El nombre del archivo es obligatorio y no puede superar los 255 caracteres.");

        RuleFor(x => x.Contenido)
            .NotNull()
            .WithMessage("El archivo corregido es obligatorio.");
    }
}
