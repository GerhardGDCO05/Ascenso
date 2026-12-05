using Ascenso.Programas.Domain.Convocatorias.Entidades;
using Ascenso.Programas.Domain.Excepciones;
using FluentValidation;

namespace Ascenso.Programas.Application.Convocatorias.Comandos.EditarDocumentoRequerido;

public sealed class EditarDocumentoRequeridoCommandValidator : AbstractValidator<EditarDocumentoRequeridoCommand>
{
    public EditarDocumentoRequeridoCommandValidator()
    {
        RuleFor(cmd => cmd.ConvocatoriaId)
            .NotEqual(Guid.Empty);

        RuleFor(cmd => cmd.DocumentoId)
            .NotEqual(Guid.Empty);

        RuleFor(cmd => cmd.TipoDocumento)
            .NotEmpty()
            .MaximumLength(60)
            .WithErrorCode(DocumentoRequeridoInvalidoException.CodigoError);

        RuleFor(cmd => cmd.Nombre)
            .NotEmpty()
            .MaximumLength(200)
            .WithErrorCode(DocumentoRequeridoInvalidoException.CodigoError);

        RuleFor(cmd => cmd.Descripcion)
            .MaximumLength(1000)
            .WithErrorCode(DocumentoRequeridoInvalidoException.CodigoError);

        RuleFor(cmd => cmd.TamanioMaximoMb)
            .InclusiveBetween(1, DocumentoRequerido.TamanioMaximoPermitidoMb)
            .WithErrorCode(DocumentoRequeridoInvalidoException.CodigoError);

        RuleFor(cmd => cmd.TiposMimePermitidos)
            .NotEmpty()
            .Must(mimes => mimes is not null && mimes.Any(m => !string.IsNullOrWhiteSpace(m)))
            .WithErrorCode(DocumentoRequeridoInvalidoException.CodigoError);

        RuleFor(cmd => cmd.UsuarioModificacionId)
            .NotEqual(Guid.Empty);
    }
}
