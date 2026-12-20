using Ascenso.Plataforma.Domain.Comunicaciones.Entidades;
using Ascenso.Plataforma.Domain.Excepciones;
using FluentValidation;

namespace Ascenso.Plataforma.Application.Comunicaciones.Comandos.NotificarAsignacionEvaluadores;

public sealed class NotificarAsignacionEvaluadoresCommandValidator : AbstractValidator<NotificarAsignacionEvaluadoresCommand>
{
    public NotificarAsignacionEvaluadoresCommandValidator()
    {
        RuleFor(x => x.ConvocatoriaId)
            .NotEmpty()
            .WithErrorCode(NotificacionComiteInvalidaException.CodigoError);

        RuleFor(x => x.ProgramaBecaId)
            .NotEmpty()
            .WithErrorCode(NotificacionComiteInvalidaException.CodigoError);

        RuleFor(x => x.NombrePrograma)
            .NotEmpty()
            .MaximumLength(PlazoVigilado.LongitudMaximaNombrePrograma)
            .WithErrorCode(NotificacionComiteInvalidaException.CodigoError);

        RuleFor(x => x.FechaLimiteEvaluacion)
            .Must(fecha => fecha != default)
            .WithErrorCode(NotificacionComiteInvalidaException.CodigoError)
            .WithMessage("La fecha límite de evaluación es obligatoria.");

        RuleFor(x => x.Asignaciones)
            .NotEmpty()
            .WithErrorCode(NotificacionComiteInvalidaException.CodigoError);

        RuleForEach(x => x.Asignaciones).ChildRules(asignacion =>
        {
            asignacion.RuleFor(a => a.AsignacionEvaluacionId)
                .NotEmpty()
                .WithErrorCode(NotificacionComiteInvalidaException.CodigoError);

            asignacion.RuleFor(a => a.EvaluadorId)
                .NotEmpty()
                .WithErrorCode(NotificacionComiteInvalidaException.CodigoError);

            asignacion.RuleFor(a => a.CodigoExpediente)
                .NotEmpty()
                .MaximumLength(PlazoVigilado.LongitudMaximaCodigoExpediente)
                .WithErrorCode(NotificacionComiteInvalidaException.CodigoError);
        });
    }
}
