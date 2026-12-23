using Ascenso.Postulaciones.Domain.Postulaciones.Agregados;
using FluentValidation;

namespace Ascenso.Postulaciones.Application.Postulaciones.Comandos.OtorgarPostulacion;

public sealed class OtorgarPostulacionCommandValidator
    : AbstractValidator<OtorgarPostulacionCommand>
{
    public const string CodigoPostulacionIdRequerido = "POSTULACION_ID_REQUERIDO";
    public const string CodigoIdempotencyKeyRequerida = "IDEMPOTENCY_KEY_REQUERIDA";
    public const string CodigoIdempotencyKeyInvalida = "IDEMPOTENCY_KEY_INVALIDA";

    public OtorgarPostulacionCommandValidator()
    {
        RuleFor(c => c.PostulacionId)
            .NotEmpty()
            .WithErrorCode(CodigoPostulacionIdRequerido)
            .WithMessage("El identificador de la postulación es obligatorio.");

        RuleFor(c => c.ClaveIdempotencia)
            .Cascade(CascadeMode.Stop)
            .Must(clave => !string.IsNullOrWhiteSpace(clave))
            .WithErrorCode(CodigoIdempotencyKeyRequerida)
            .WithMessage("El encabezado Idempotency-Key es obligatorio.")
            .Must(clave => clave!.Trim().Length <= Postulacion.LongitudMaximaClaveIdempotencia)
            .WithErrorCode(CodigoIdempotencyKeyInvalida)
            .WithMessage(
                $"El encabezado Idempotency-Key no puede superar los {Postulacion.LongitudMaximaClaveIdempotencia} caracteres.");
    }
}
