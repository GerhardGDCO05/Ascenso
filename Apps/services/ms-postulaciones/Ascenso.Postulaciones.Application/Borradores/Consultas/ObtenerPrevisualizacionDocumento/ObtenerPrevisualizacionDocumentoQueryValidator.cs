using FluentValidation;

namespace Ascenso.Postulaciones.Application.Borradores.Consultas.ObtenerPrevisualizacionDocumento;

public sealed class ObtenerPrevisualizacionDocumentoQueryValidator
    : AbstractValidator<ObtenerPrevisualizacionDocumentoQuery>
{
    public ObtenerPrevisualizacionDocumentoQueryValidator()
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
