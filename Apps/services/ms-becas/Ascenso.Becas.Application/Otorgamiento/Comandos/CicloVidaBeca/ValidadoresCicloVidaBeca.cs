using Ascenso.Becas.Domain.Enums;
using FluentValidation;

namespace Ascenso.Becas.Application.Otorgamiento.Comandos.CicloVidaBeca;

public sealed class SuspenderBecaValidator : AbstractValidator<SuspenderBecaCommand>
{
    public SuspenderBecaValidator()
    {
        RuleFor(item => item.BecaId).NotEmpty();
        RuleFor(item => item.Tipo).Equal(TipoSuspensionBeca.Manual);
        RuleFor(item => item.Motivo).NotEmpty().MaximumLength(1000)
            .Must(valor => valor?.Trim().Length >= 10).WithMessage("El motivo requiere al menos 10 caracteres.");
        RuleFor(item => item.RequisitosParaReanudar).NotEmpty().MaximumLength(1000);
        RuleFor(item => item.FechaInicio).NotEmpty();
        RuleFor(item => item.FechaRevision)
            .GreaterThanOrEqualTo(item => item.FechaInicio)
            .When(item => item.FechaRevision.HasValue);
        RuleFor(item => item).Must(item => item.EsIndefinida != item.FechaRevision.HasValue)
            .WithMessage("La suspensión requiere una fecha de revisión o una marca indefinida.");
        RuleFor(item => item.Justificacion).NotEmpty().MaximumLength(2000)
            .Must(valor => valor?.Trim().Length >= 10).WithMessage("La justificación requiere al menos 10 caracteres.");
    }
}

public sealed class ReanudarBecaValidator : AbstractValidator<ReanudarBecaCommand>
{
    public ReanudarBecaValidator()
    {
        RuleFor(item => item.BecaId).NotEmpty();
        RuleFor(item => item.Justificacion).NotEmpty().MaximumLength(2000)
            .Must(valor => valor?.Trim().Length >= 10).WithMessage("La justificación requiere al menos 10 caracteres.");
    }
}

public sealed class RevocarBecaDefinitivamenteValidator
    : AbstractValidator<RevocarBecaDefinitivamenteCommand>
{
    public RevocarBecaDefinitivamenteValidator()
    {
        RuleFor(item => item.BecaId).NotEmpty();
        RuleFor(item => item.Justificacion).NotEmpty().MaximumLength(2000)
            .Must(valor => valor?.Trim().Length >= 10).WithMessage("La justificación requiere al menos 10 caracteres.");
        RuleFor(item => item.CodigoOtp).NotEmpty();
    }
}
