using FluentValidation;

namespace Ascenso.Programas.Application.Programas.Comandos.ActivarReservaInterna;

public sealed class ActivarReservaInternaCommandValidator : AbstractValidator<ActivarReservaInternaCommand>
{
    public ActivarReservaInternaCommandValidator()
    {
        RuleFor(x => x.ProgramaBecaId)
            .NotEmpty()
            .WithErrorCode("PROGRAMA_ID_REQUERIDO")
            .WithMessage("El identificador del programa de becas es obligatorio.");

        RuleFor(x => x.ReservaId)
            .NotEmpty()
            .WithErrorCode("RESERVA_ID_REQUERIDA")
            .WithMessage("El identificador de la reserva es obligatorio.");

        RuleFor(x => x.UsuarioModificacionId)
            .NotEmpty()
            .WithErrorCode("USUARIO_MODIFICACION_REQUERIDO")
            .WithMessage("El identificador del usuario modificador es obligatorio.");
    }
}
