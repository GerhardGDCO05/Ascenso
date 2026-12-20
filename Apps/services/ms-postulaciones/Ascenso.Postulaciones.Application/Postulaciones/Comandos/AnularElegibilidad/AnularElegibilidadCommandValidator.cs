using Ascenso.Postulaciones.Domain.Postulaciones.Entidades;
using FluentValidation;

namespace Ascenso.Postulaciones.Application.Postulaciones.Comandos.AnularElegibilidad;

public sealed class AnularElegibilidadCommandValidator
    : AbstractValidator<AnularElegibilidadCommand>
{
    public AnularElegibilidadCommandValidator()
    {
        RuleFor(c => c.PostulacionId)
            .NotEmpty()
            .WithMessage("El identificador de la postulación es obligatorio.");

        RuleFor(c => c.Justificacion)
            .Must(j => !string.IsNullOrWhiteSpace(j)
                && j.Trim().Length >= VerificacionElegibilidad.LongitudMinimaJustificacionAnulacion)
            .WithErrorCode("JUSTIFICACION_REQUERIDA")
            .WithMessage(
                $"La justificación de anulación es obligatoria y debe tener al menos {VerificacionElegibilidad.LongitudMinimaJustificacionAnulacion} caracteres.");
    }
}
