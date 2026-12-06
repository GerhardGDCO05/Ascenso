using FluentValidation;

namespace Ascenso.Postulaciones.Application.Borradores.Comandos.CargarDocumentoBorrador;

public sealed class CargarDocumentoBorradorCommandValidator
    : AbstractValidator<CargarDocumentoBorradorCommand>
{
    public CargarDocumentoBorradorCommandValidator()
    {
        RuleFor(x => x.BorradorId)
            .NotEmpty()
            .WithErrorCode("BORRADOR_ID_REQUERIDO")
            .WithMessage("El identificador del borrador es obligatorio.");

        RuleFor(x => x.DocumentoRequeridoId)
            .NotEmpty()
            .WithErrorCode("DOCUMENTO_REQUERIDO_ID_REQUERIDO")
            .WithMessage("El identificador del documento requerido es obligatorio.");

        RuleFor(x => x.NombreArchivoOriginal)
            .NotEmpty()
            .MaximumLength(255)
            .WithErrorCode("NOMBRE_ARCHIVO_REQUERIDO")
            .WithMessage("El nombre del archivo es obligatorio.");

        RuleFor(x => x.Contenido)
            .NotNull()
            .WithErrorCode("CONTENIDO_ARCHIVO_REQUERIDO")
            .WithMessage("El contenido del archivo es obligatorio.");
    }
}
