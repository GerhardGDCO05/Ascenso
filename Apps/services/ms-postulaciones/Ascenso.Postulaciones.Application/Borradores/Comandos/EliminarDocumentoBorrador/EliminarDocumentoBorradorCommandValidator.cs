using FluentValidation;

namespace Ascenso.Postulaciones.Application.Borradores.Comandos.EliminarDocumentoBorrador;

public sealed class EliminarDocumentoBorradorCommandValidator
    : AbstractValidator<EliminarDocumentoBorradorCommand>
{
    public EliminarDocumentoBorradorCommandValidator()
    {
        RuleFor(x => x.BorradorId)
            .NotEmpty()
            .WithErrorCode("BORRADOR_ID_REQUERIDO")
            .WithMessage("El identificador del borrador es obligatorio.");

        RuleFor(x => x.DocumentoRequeridoId)
            .NotEmpty()
            .WithErrorCode("DOCUMENTO_REQUERIDO_ID_REQUERIDO")
            .WithMessage("El identificador del documento requerido es obligatorio.");
    }
}
