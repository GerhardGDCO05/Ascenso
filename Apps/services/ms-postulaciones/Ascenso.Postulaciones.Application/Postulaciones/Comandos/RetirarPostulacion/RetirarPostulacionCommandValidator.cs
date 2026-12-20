using Ascenso.Postulaciones.Domain.Postulaciones.Agregados;
using FluentValidation;

namespace Ascenso.Postulaciones.Application.Postulaciones.Comandos.RetirarPostulacion;

public sealed class RetirarPostulacionCommandValidator
    : AbstractValidator<RetirarPostulacionCommand>
{
    public RetirarPostulacionCommandValidator()
    {
        RuleFor(c => c.PostulacionId)
            .NotEmpty()
            .WithMessage("El identificador de la postulación es obligatorio.");

        RuleFor(c => c.Motivo)
            .Must(m => m is null || m.Trim().Length <= Postulacion.LongitudMaximaMotivoRetiro)
            .WithMessage(
                $"El motivo opcional de retiro no puede superar los {Postulacion.LongitudMaximaMotivoRetiro} caracteres.");
    }
}
