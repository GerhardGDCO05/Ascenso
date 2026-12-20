using Ascenso.Postulaciones.Domain.Enums;
using FluentValidation;

namespace Ascenso.Postulaciones.Application.Asignaciones.Consultas.ObtenerMisAsignaciones;

public sealed class ObtenerMisAsignacionesQueryValidator
    : AbstractValidator<ObtenerMisAsignacionesQuery>
{
    public ObtenerMisAsignacionesQueryValidator()
    {
        RuleFor(x => x.Pagina)
            .GreaterThanOrEqualTo(1)
            .WithErrorCode("VALIDACION_FALLIDA")
            .WithMessage("El número de página debe ser mayor o igual a 1.");

        RuleFor(x => x.Tamano)
            .InclusiveBetween(
                ObtenerMisAsignacionesQuery.TamanoMinimo,
                ObtenerMisAsignacionesQuery.TamanoMaximo)
            .WithErrorCode("VALIDACION_FALLIDA")
            .WithMessage(
                $"El tamaño de página debe estar entre {ObtenerMisAsignacionesQuery.TamanoMinimo} y {ObtenerMisAsignacionesQuery.TamanoMaximo}.");

        RuleFor(x => x.Estado)
            .Must(EsEstadoValido)
            .WithErrorCode("VALIDACION_FALLIDA")
            .WithMessage("El estado de asignación indicado no es válido.")
            .When(x => !string.IsNullOrWhiteSpace(x.Estado));
    }

    private static bool EsEstadoValido(string? estado)
    {
        try
        {
            _ = CodigoEnum.DesdeCodigo<EstadoAsignacionEvaluacion>(estado!);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
