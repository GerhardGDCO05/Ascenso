using Ascenso.Postulaciones.Domain.Enums;
using FluentValidation;

namespace Ascenso.Postulaciones.Application.Postulaciones.Consultas.ListarPostulacionesEquipo;

public sealed class ListarPostulacionesEquipoQueryValidator
    : AbstractValidator<ListarPostulacionesEquipoQuery>
{
    public ListarPostulacionesEquipoQueryValidator()
    {
        RuleFor(x => x.Pagina)
            .GreaterThanOrEqualTo(1)
            .WithMessage("El número de página debe ser mayor o igual a 1.");

        RuleFor(x => x.TamanioPagina)
            .InclusiveBetween(1, 100)
            .WithMessage("El tamaño de página debe estar entre 1 y 100 registros.");

        RuleFor(x => x.Busqueda)
            .MaximumLength(120)
            .WithMessage("El texto de búsqueda no puede exceder los 120 caracteres.");

        RuleFor(x => x.Estado)
            .Must(EsEstadoValido)
            .When(x => !string.IsNullOrWhiteSpace(x.Estado))
            .WithMessage("El estado indicado no es un estado válido de postulación.");
    }

    private static bool EsEstadoValido(string? codigo)
    {
        if (string.IsNullOrWhiteSpace(codigo))
        {
            return true;
        }

        try
        {
            _ = CodigoEnum.DesdeCodigo<EstadoPostulacion>(codigo);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
