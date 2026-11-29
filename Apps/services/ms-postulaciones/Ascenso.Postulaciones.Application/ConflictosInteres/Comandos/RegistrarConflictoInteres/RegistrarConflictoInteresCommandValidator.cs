using Ascenso.Postulaciones.Domain.ConflictosInteres.Agregados;
using FluentValidation;

namespace Ascenso.Postulaciones.Application.ConflictosInteres.Comandos.RegistrarConflictoInteres;

public sealed class RegistrarConflictoInteresCommandValidator
    : AbstractValidator<RegistrarConflictoInteresCommand>
{
    public const string CodigoValidacionFallida = "VALIDACION_FALLIDA";

    public RegistrarConflictoInteresCommandValidator()
    {
        RuleFor(x => x.PostulacionId)
            .NotEmpty()
            .WithErrorCode(CodigoValidacionFallida)
            .WithMessage("El identificador de la postulación es obligatorio.");

        RuleFor(x => x.MotivoJustificado)
            .NotEmpty()
            .WithErrorCode(CodigoValidacionFallida)
            .WithMessage("El motivo justificado del conflicto de interés es obligatorio.")
            .Must(motivo =>
            {
                if (string.IsNullOrWhiteSpace(motivo))
                {
                    return true;
                }

                var longitud = motivo.Trim().Length;
                return longitud >= ConflictoInteres.LongitudMinimaMotivo
                    && longitud <= ConflictoInteres.LongitudMaximaMotivo;
            })
            .WithErrorCode(CodigoValidacionFallida)
            .WithMessage(
                $"El motivo justificado debe tener entre {ConflictoInteres.LongitudMinimaMotivo} y {ConflictoInteres.LongitudMaximaMotivo} caracteres.");

        RuleFor(x => x.RolDeclaranteSolicitado)
            .IsInEnum()
            .When(x => x.RolDeclaranteSolicitado.HasValue)
            .WithErrorCode(CodigoValidacionFallida)
            .WithMessage("El rol declarante indicado no es válido.");

        RuleFor(x => x.IpOrigen)
            .Must(ip => string.IsNullOrWhiteSpace(ip)
                || ip.Trim().Length <= ConflictoInteres.LongitudMaximaIpOrigen)
            .When(x => x.IpOrigen is not null)
            .WithErrorCode(CodigoValidacionFallida)
            .WithMessage(
                $"La dirección IP de origen no puede superar los {ConflictoInteres.LongitudMaximaIpOrigen} caracteres.");
    }
}
