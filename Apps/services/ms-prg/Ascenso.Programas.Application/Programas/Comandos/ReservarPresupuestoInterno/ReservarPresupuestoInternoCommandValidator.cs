using FluentValidation;

namespace Ascenso.Programas.Application.Programas.Comandos.ReservarPresupuestoInterno;

public sealed class ReservarPresupuestoInternoCommandValidator : AbstractValidator<ReservarPresupuestoInternoCommand>
{
    public ReservarPresupuestoInternoCommandValidator()
    {
        RuleFor(x => x.BecaId)
            .Must(id => id != Guid.Empty)
            .WithErrorCode("VALIDACION_INVALIDA")
            .WithMessage("El identificador de la beca no puede estar vacío.");

        RuleFor(x => x.SaldoAnterior)
            .Must((x, saldo) => x.BecaAnteriorId is Guid id && id != Guid.Empty
                && x.ReservaAnteriorId is Guid reserva && reserva != Guid.Empty
                && x.Cupos == 0 && string.Equals(x.ReferenciaTipo?.Trim(), "RENOVACION", StringComparison.OrdinalIgnoreCase)
                && saldo is decimal valor && valor >= 0m && decimal.Round(valor, 2) == valor)
            .When(x => x.BecaAnteriorId.HasValue || x.ReservaAnteriorId.HasValue || x.SaldoAnterior.HasValue)
            .WithErrorCode("VALIDACION_INVALIDA")
            .WithMessage("La continuidad requiere beca anterior, reserva anterior, saldo anterior y cero cupos adicionales.");

        RuleFor(x => x.ProgramaBecaId)
            .NotEmpty()
            .WithErrorCode("PROGRAMA_ID_REQUERIDO")
            .WithMessage("El identificador del programa de becas es obligatorio.");

        RuleFor(x => x.ReferenciaTipo)
            .NotEmpty()
            .Must(tipo => string.Equals(tipo?.Trim(), "OFERTA_BECA", StringComparison.OrdinalIgnoreCase)
                || string.Equals(tipo?.Trim(), "RENOVACION", StringComparison.OrdinalIgnoreCase))
            .WithErrorCode("TIPO_REFERENCIA_INVALIDO")
            .WithMessage("El tipo de referencia debe ser 'OFERTA_BECA' o 'RENOVACION'.");

        RuleFor(x => x.ReferenciaId)
            .NotEmpty()
            .WithErrorCode("REFERENCIA_ID_REQUERIDA")
            .WithMessage("El identificador de la referencia es obligatorio.");

        RuleFor(x => x.PeriodoAcademicoId)
            .NotEmpty()
            .WithErrorCode("PERIODO_ACADEMICO_REQUERIDO")
            .WithMessage("El identificador del período académico es obligatorio.");

        RuleFor(x => x.Monto)
            .GreaterThan(0.00m)
            .Must(monto => decimal.Round(monto, 2, MidpointRounding.AwayFromZero) == monto)
            .WithErrorCode("MONTO_RESERVA_INVALIDO")
            .WithMessage("El monto a reservar debe ser mayor que cero con máximo dos decimales.");

        RuleFor(x => x.Cupos)
            .GreaterThanOrEqualTo(0)
            .WithErrorCode("CUPOS_RESERVA_INVALIDOS")
            .WithMessage("La cantidad de cupos no puede ser negativa.");

        RuleFor(x => x.Cupos)
            .GreaterThanOrEqualTo(1)
            .When(x => string.Equals(x.ReferenciaTipo?.Trim(), "OFERTA_BECA", StringComparison.OrdinalIgnoreCase))
            .WithErrorCode("CUPOS_RESERVA_INVALIDOS")
            .WithMessage("Una reserva de oferta de beca debe reservar al menos un cupo.");

        RuleFor(x => x.UsuarioAutorId)
            .NotEmpty()
            .WithErrorCode("USUARIO_AUTOR_REQUERIDO")
            .WithMessage("El identificador del usuario autor es obligatorio.");
    }
}
