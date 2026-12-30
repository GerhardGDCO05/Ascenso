using FluentValidation;

namespace Ascenso.Programas.Application.Programas.Comandos.RegistrarMovimientoPresupuestoInterno;

public sealed class RegistrarMovimientoPresupuestoInternoCommandValidator
    : AbstractValidator<RegistrarMovimientoPresupuestoInternoCommand>
{
    public const string TipoDesembolsoConfirmado = "DESEMBOLSO_CONFIRMADO";
    public const string TipoSuspension = "SUSPENSION";
    public const string TipoReanudacion = "REANUDACION";
    public const string TipoRevocacion = "REVOCACION";
    private const string CodigoValidacion = "VALIDACION_INVALIDA";

    private static readonly HashSet<string> _tiposValidos = new(StringComparer.Ordinal)
    {
        TipoDesembolsoConfirmado,
        TipoSuspension,
        TipoReanudacion,
        TipoRevocacion
    };

    public RegistrarMovimientoPresupuestoInternoCommandValidator()
    {
        RuleFor(comando => comando.ReservaId)
            .Must((comando, id) => id is null || (id != Guid.Empty &&
                string.Equals(comando.TipoMovimiento?.Trim(), TipoRevocacion, StringComparison.OrdinalIgnoreCase)))
            .WithErrorCode(CodigoValidacion)
            .WithMessage("La reserva de oferta solo se permite para una revocación.");

        RuleFor(comando => comando.ProgramaBecaId)
            .NotEmpty()
            .WithErrorCode(CodigoValidacion)
            .WithMessage("El identificador del programa de becas es obligatorio.");

        RuleFor(comando => comando.BecaId)
            .NotEmpty()
            .WithErrorCode(CodigoValidacion)
            .WithMessage("El identificador de la beca es obligatorio.");

        RuleFor(comando => comando.PeriodoAcademicoId)
            .NotEmpty()
            .WithErrorCode(CodigoValidacion)
            .WithMessage("El identificador del período académico es obligatorio.");

        RuleFor(comando => comando.ReferenciaId)
            .NotEmpty()
            .WithErrorCode(CodigoValidacion)
            .WithMessage("La referencia externa del movimiento es obligatoria.");

        RuleFor(comando => comando.UsuarioAutorId)
            .NotEmpty()
            .WithErrorCode(CodigoValidacion)
            .WithMessage("El identificador del actor es obligatorio.");

        RuleFor(comando => comando.TipoMovimiento)
            .NotEmpty()
            .WithErrorCode(CodigoValidacion)
            .Must(tipo => !string.IsNullOrWhiteSpace(tipo) && _tiposValidos.Contains(tipo.Trim().ToUpperInvariant()))
            .WithErrorCode(CodigoValidacion)
            .WithMessage("El tipo de movimiento debe ser DESEMBOLSO_CONFIRMADO, SUSPENSION, REANUDACION o REVOCACION.");

        RuleFor(comando => comando.Monto)
            .GreaterThanOrEqualTo(0.00m)
            .WithErrorCode(CodigoValidacion)
            .WithMessage("El monto del movimiento no puede ser negativo.")
            .Must(monto => decimal.Round(monto, 2) == monto)
            .WithErrorCode(CodigoValidacion)
            .WithMessage("El monto del movimiento admite como máximo dos decimales.");

        RuleFor(comando => comando.Monto)
            .GreaterThan(0.00m)
            .When(comando => string.Equals(
                comando.TipoMovimiento?.Trim(),
                TipoDesembolsoConfirmado,
                StringComparison.OrdinalIgnoreCase))
            .WithErrorCode(CodigoValidacion)
            .WithMessage("El monto para DESEMBOLSO_CONFIRMADO debe ser mayor que cero.");
    }
}
