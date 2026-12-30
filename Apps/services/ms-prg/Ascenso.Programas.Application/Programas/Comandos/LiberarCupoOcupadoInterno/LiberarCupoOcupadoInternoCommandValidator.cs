using FluentValidation;

namespace Ascenso.Programas.Application.Programas.Comandos.LiberarCupoOcupadoInterno;

public sealed class LiberarCupoOcupadoInternoCommandValidator : AbstractValidator<LiberarCupoOcupadoInternoCommand>
{
    public LiberarCupoOcupadoInternoCommandValidator()
    {
        RuleFor(x => x.MontoPendiente)
            .Must((x, monto) => x.ReservaId.HasValue == monto.HasValue && x.ReservaId != Guid.Empty
                && (monto is null || (monto.Value >= 0m && decimal.Round(monto.Value, 2) == monto.Value)))
            .WithErrorCode("VALIDACION_INVALIDA")
            .WithMessage("El saldo de conclusión debe estar informado para la reserva, con un máximo de dos decimales.");

        RuleFor(x => x.ProgramaBecaId)
            .NotEmpty()
            .WithErrorCode("VALIDACION_INVALIDA")
            .WithMessage("El identificador del programa de becas es obligatorio.");

        RuleFor(x => x.BecaId)
            .NotEmpty()
            .WithErrorCode("VALIDACION_INVALIDA")
            .WithMessage("El identificador de la beca es obligatorio.");

        RuleFor(x => x.PeriodoAcademicoId)
            .NotEmpty()
            .WithErrorCode("VALIDACION_INVALIDA")
            .WithMessage("El identificador del período académico es obligatorio.");

        RuleFor(x => x.Motivo)
            .NotEmpty()
            .WithErrorCode("VALIDACION_INVALIDA")
            .WithMessage("El motivo de liberación del cupo es obligatorio.")
            .MaximumLength(500)
            .WithErrorCode("VALIDACION_INVALIDA")
            .WithMessage("El motivo de liberación del cupo no puede superar los 500 caracteres.");

        RuleFor(x => x.UsuarioAutorId)
            .NotEmpty()
            .WithErrorCode("VALIDACION_INVALIDA")
            .WithMessage("El identificador del usuario autor es obligatorio.");
    }
}
