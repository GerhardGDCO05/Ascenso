using FluentValidation;

namespace Ascenso.Postulaciones.Application.Postulaciones.Consultas.VerificarTitularidadPostulacion;

public sealed class VerificarTitularidadPostulacionQueryValidator
    : AbstractValidator<VerificarTitularidadPostulacionQuery>
{
    public VerificarTitularidadPostulacionQueryValidator()
    {
        RuleFor(q => q.PostulacionId)
            .NotEmpty()
            .WithErrorCode("POSTULACION_ID_REQUERIDO")
            .WithMessage("El identificador de la postulación es obligatorio.");

        RuleFor(q => q.UsuarioId)
            .NotEmpty()
            .WithErrorCode("USUARIO_ID_REQUERIDO")
            .WithMessage("El identificador del usuario es obligatorio.");
    }
}
