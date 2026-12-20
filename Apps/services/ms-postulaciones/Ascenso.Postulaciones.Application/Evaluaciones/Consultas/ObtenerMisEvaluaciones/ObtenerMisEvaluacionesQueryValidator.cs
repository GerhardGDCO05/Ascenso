using Ascenso.Postulaciones.Domain.Enums;
using FluentValidation;

namespace Ascenso.Postulaciones.Application.Evaluaciones.Consultas.ObtenerMisEvaluaciones;

public sealed class ObtenerMisEvaluacionesQueryValidator
    : AbstractValidator<ObtenerMisEvaluacionesQuery>
{
    public ObtenerMisEvaluacionesQueryValidator()
    {
        RuleFor(x => x.Pagina)
            .GreaterThanOrEqualTo(1)
            .WithErrorCode("VALIDACION_FALLIDA")
            .WithMessage("El número de página debe ser mayor o igual a 1.");

        RuleFor(x => x.Tamano)
            .InclusiveBetween(
                ObtenerMisEvaluacionesQuery.TamanoMinimo,
                ObtenerMisEvaluacionesQuery.TamanoMaximo)
            .WithErrorCode("VALIDACION_FALLIDA")
            .WithMessage(
                $"El tamaño de página debe estar entre {ObtenerMisEvaluacionesQuery.TamanoMinimo} y {ObtenerMisEvaluacionesQuery.TamanoMaximo}.");

        RuleFor(x => x.Estado)
            .Must(EsEstadoValido)
            .WithErrorCode("VALIDACION_FALLIDA")
            .WithMessage("El estado de evaluación indicado no es válido.")
            .When(x => !string.IsNullOrWhiteSpace(x.Estado));
    }

    private static bool EsEstadoValido(string? estado)
    {
        try
        {
            _ = CodigoEnum.DesdeCodigo<EstadoEvaluacion>(estado!);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
