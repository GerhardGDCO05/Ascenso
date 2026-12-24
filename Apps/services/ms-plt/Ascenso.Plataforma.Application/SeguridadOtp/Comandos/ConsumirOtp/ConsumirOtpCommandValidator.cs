using Ascenso.Plataforma.Domain.SeguridadOtp.Agregados;
using Ascenso.Plataforma.Domain.SeguridadOtp.Enums;
using FluentValidation;

namespace Ascenso.Plataforma.Application.SeguridadOtp.Comandos.ConsumirOtp;

public sealed class ConsumirOtpCommandValidator : AbstractValidator<ConsumirOtpCommand>
{
    public ConsumirOtpCommandValidator()
    {
        RuleFor(x => x.AutorizacionOtpId)
            .NotEmpty()
            .WithErrorCode("AUTORIZACION_OTP_ID_REQUERIDA");

        RuleFor(x => x.UsuarioId)
            .NotEmpty()
            .WithErrorCode("USUARIO_ID_REQUERIDO");

        RuleFor(x => x.Operacion)
            .NotEmpty()
            .WithErrorCode("OPERACION_OTP_REQUERIDA")
            .Must(operacion => TipoOperacionOtpExtensions.IntentarDesdeCodigo(operacion, out _))
            .WithErrorCode("OPERACION_OTP_INVALIDA");

        RuleFor(x => x.RecursoTipo)
            .NotEmpty()
            .WithErrorCode("RECURSO_TIPO_REQUERIDO")
            .MaximumLength(AutorizacionOTP.LongitudMaximaRecursoTipo)
            .WithErrorCode("RECURSO_TIPO_LONGITUD_EXCEDIDA");

        RuleFor(x => x.RecursoId)
            .NotEmpty()
            .WithErrorCode("RECURSO_ID_REQUERIDO");

        RuleFor(x => x.HuellaPayload)
            .NotEmpty()
            .WithErrorCode("HUELLA_PAYLOAD_REQUERIDA")
            .MaximumLength(AutorizacionOTP.LongitudMaximaHuellaPayload)
            .WithErrorCode("HUELLA_PAYLOAD_LONGITUD_EXCEDIDA");

        RuleFor(x => x.Codigo)
            .NotEmpty()
            .WithErrorCode("CODIGO_OTP_REQUERIDO")
            .MaximumLength(32)
            .WithErrorCode("CODIGO_OTP_LONGITUD_EXCEDIDA");

        RuleFor(x => x.ClaveIdempotencia)
            .NotEmpty()
            .WithErrorCode("CLAVE_IDEMPOTENCIA_REQUERIDA")
            .MaximumLength(AutorizacionOTP.LongitudMaximaClaveIdempotencia)
            .WithErrorCode("CLAVE_IDEMPOTENCIA_LONGITUD_EXCEDIDA");

        RuleFor(x => x.CorrelationId)
            .NotEmpty()
            .WithErrorCode("CORRELATION_ID_REQUERIDO")
            .MaximumLength(128)
            .WithErrorCode("CORRELATION_ID_LONGITUD_EXCEDIDA");
    }
}
