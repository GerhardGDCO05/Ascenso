using Ascenso.Plataforma.Domain.SeguridadOtp.Agregados;
using Ascenso.Plataforma.Domain.SeguridadOtp.Enums;
using FluentValidation;

namespace Ascenso.Plataforma.Application.SeguridadOtp.Comandos.SolicitarOtp;

public sealed class SolicitarOtpCommandValidator : AbstractValidator<SolicitarOtpCommand>
{
    public SolicitarOtpCommandValidator()
    {
        RuleFor(x => x.Operacion)
            .NotEmpty()
            .WithErrorCode("OPERACION_OTP_REQUERIDA")
            .Must(operacion => TipoOperacionOtpExtensions.IntentarDesdeCodigo(operacion, out _))
            .WithErrorCode("OPERACION_OTP_INVALIDA")
            .WithMessage("La operación OTP debe ser CONFIRMAR_DESEMBOLSO, REVOCAR_BECA o MODIFICAR_DATOS_PAGO.");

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
    }
}
