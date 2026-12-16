using FluentValidation;

namespace Ascenso.Programas.Application.Programas.Comandos.LiberarReservaInterna;

public sealed class LiberarReservaInternaCommandValidator : AbstractValidator<LiberarReservaInternaCommand>
{
    public LiberarReservaInternaCommandValidator()
    {
        RuleFor(x => x.ProgramaBecaId)
            .NotEmpty()
            .WithErrorCode("PROGRAMA_ID_REQUERIDO")
            .WithMessage("El identificador del programa de becas es obligatorio.");

        RuleFor(x => x.ReservaId)
            .NotEmpty()
            .WithErrorCode("RESERVA_ID_REQUERIDA")
            .WithMessage("El identificador de la reserva es obligatorio.");

        RuleFor(x => x.Motivo)
            .MaximumLength(500)
            .When(x => !string.IsNullOrWhiteSpace(x.Motivo))
            .WithErrorCode("MOTIVO_LIBERACION_INVALIDO")
            .WithMessage("El motivo de liberación no puede superar los 500 caracteres.");

        RuleFor(x => x.UsuarioModificacionId)
            .NotEmpty()
            .WithErrorCode("USUARIO_MODIFICACION_REQUERIDO")
            .WithMessage("El identificador del usuario modificador es obligatorio.");
    }
}
