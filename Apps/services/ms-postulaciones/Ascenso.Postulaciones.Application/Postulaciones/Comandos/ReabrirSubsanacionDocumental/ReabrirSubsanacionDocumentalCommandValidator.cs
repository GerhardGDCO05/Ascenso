using Ascenso.Postulaciones.Domain.Postulaciones.Agregados;
using FluentValidation;

namespace Ascenso.Postulaciones.Application.Postulaciones.Comandos.ReabrirSubsanacionDocumental;

public sealed class ReabrirSubsanacionDocumentalCommandValidator
    : AbstractValidator<ReabrirSubsanacionDocumentalCommand>
{
    public ReabrirSubsanacionDocumentalCommandValidator()
    {
        RuleFor(x => x.PostulacionId)
            .NotEmpty()
            .WithMessage("El identificador de la postulación es obligatorio.");

        RuleFor(x => x.Justificacion)
            .NotEmpty()
            .MinimumLength(Postulacion.LongitudMinimaJustificacionReapertura)
            .MaximumLength(1000)
            .WithMessage(
                $"La justificación es obligatoria y debe tener al menos {Postulacion.LongitudMinimaJustificacionReapertura} caracteres.");

        RuleFor(x => x.NuevaFechaLimiteCorreccion)
            .NotEmpty()
            .WithMessage("La nueva fecha límite de corrección es obligatoria.");
    }
}
