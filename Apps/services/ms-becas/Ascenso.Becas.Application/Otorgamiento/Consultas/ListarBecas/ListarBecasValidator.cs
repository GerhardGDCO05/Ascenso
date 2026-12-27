using Ascenso.Becas.Domain.Enums;
using FluentValidation;

namespace Ascenso.Becas.Application.Otorgamiento.Consultas.ListarBecas;

/// <summary>
/// Valida los parámetros de paginación, filtros e identificadores del listado de becas.
/// </summary>
public sealed class ListarBecasValidator : AbstractValidator<ListarBecasQuery>
{
    public const int LongitudMaximaBusqueda = 100;
    public const int TamanoPaginaMinimo = 1;
    public const int TamanoPaginaMaximo = 50;

    public ListarBecasValidator()
    {
        RuleFor(q => q.Pagina)
            .GreaterThanOrEqualTo(1)
            .WithMessage("La página debe ser mayor o igual a 1.");

        RuleFor(q => q.TamanoPagina)
            .InclusiveBetween(TamanoPaginaMinimo, TamanoPaginaMaximo)
            .WithMessage($"El tamaño de página debe estar entre {TamanoPaginaMinimo} y {TamanoPaginaMaximo}.");

        RuleFor(q => q.Busqueda)
            .MaximumLength(LongitudMaximaBusqueda)
            .When(q => q.Busqueda is not null)
            .WithMessage($"La búsqueda no puede exceder {LongitudMaximaBusqueda} caracteres.");

        RuleFor(q => q.Estado)
            .Must(estado => ParserCodigoEnum.TryParse<EstadoBeca>(estado, out _))
            .When(q => !string.IsNullOrWhiteSpace(q.Estado))
            .WithMessage("El estado de beca indicado no es válido.");

        RuleFor(q => q.EstadoCompromiso)
            .Must(estado => ParserCodigoEnum.TryParse<EstadoCompromiso>(estado, out _))
            .When(q => !string.IsNullOrWhiteSpace(q.EstadoCompromiso))
            .WithMessage("El estado de compromiso indicado no es válido.");

        RuleFor(q => q.ProgramaBecaId)
            .NotEqual(Guid.Empty)
            .When(q => q.ProgramaBecaId.HasValue)
            .WithMessage("El programa de beca indicado no es válido.");

        RuleFor(q => q.PeriodoAcademicoId)
            .NotEqual(Guid.Empty)
            .When(q => q.PeriodoAcademicoId.HasValue)
            .WithMessage("El periodo académico indicado no es válido.");

        RuleFor(q => q.PostulanteEstudianteId)
            .NotEqual(Guid.Empty)
            .When(q => q.PostulanteEstudianteId.HasValue)
            .WithMessage("El postulante indicado no es válido.");
    }
}
