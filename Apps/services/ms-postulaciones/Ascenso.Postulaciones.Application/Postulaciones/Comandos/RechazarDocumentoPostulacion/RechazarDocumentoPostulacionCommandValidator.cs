using FluentValidation;

namespace Ascenso.Postulaciones.Application.Postulaciones.Comandos.RechazarDocumentoPostulacion;

public sealed class RechazarDocumentoPostulacionCommandValidator
    : AbstractValidator<RechazarDocumentoPostulacionCommand>
{
    public RechazarDocumentoPostulacionCommandValidator()
    {
        RuleFor(x => x.PostulacionId)
            .NotEmpty()
            .WithMessage("El identificador de la postulación es obligatorio.");

        RuleFor(x => x.DocumentoRequeridoId)
            .NotEmpty()
            .WithMessage("El identificador del documento requerido es obligatorio.");

        RuleFor(x => x.MotivoRechazo)
            .NotEmpty()
            .MaximumLength(1000)
            .WithMessage("El motivo de rechazo es obligatorio y no puede exceder los 1000 caracteres.");
    }
}
