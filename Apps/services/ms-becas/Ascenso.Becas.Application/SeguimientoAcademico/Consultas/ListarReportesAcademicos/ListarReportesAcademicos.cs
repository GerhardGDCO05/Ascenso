using Ascenso.Becas.Application.Despacho;
using Ascenso.Becas.Application.Otorgamiento.Consultas;
using Ascenso.Becas.Application.Otorgamiento.Dtos;
using Ascenso.Becas.Application.Otorgamiento.Puertos;
using Ascenso.Becas.Application.SeguimientoAcademico.Dtos;
using Ascenso.Becas.Domain.Enums;
using FluentValidation;

namespace Ascenso.Becas.Application.SeguimientoAcademico.Consultas.ListarReportesAcademicos;

/// <summary>
/// Consulta paginada y filtrada de reportes académicos.
/// </summary>
public sealed record ListarReportesAcademicosQuery(
    string? Busqueda,
    string? Estado,
    Guid? ProgramaBecaId,
    Guid? PeriodoAcademicoId,
    Guid? BecaId,
    Guid? PostulanteEstudianteId,
    IReadOnlyCollection<Guid>? ProgramasPermitidos,
    int Pagina = 1,
    int TamanoPagina = 10) : IQuery<PaginadoDto<ReporteAcademicoResumenDto>>;

public sealed class ListarReportesAcademicosValidator
    : AbstractValidator<ListarReportesAcademicosQuery>
{
    public const int LongitudMaximaBusqueda = 100;
    public const int TamanoPaginaMinimo = 1;
    public const int TamanoPaginaMaximo = 50;

    public ListarReportesAcademicosValidator()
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
            .Must(estado => ParserCodigoEnum.TryParse<EstadoReporteAcademico>(estado, out _))
            .When(q => !string.IsNullOrWhiteSpace(q.Estado))
            .WithMessage("El estado del reporte académico indicado no es válido.");

        RuleFor(q => q.ProgramaBecaId)
            .NotEqual(Guid.Empty)
            .When(q => q.ProgramaBecaId.HasValue)
            .WithMessage("El programa de beca indicado no es válido.");

        RuleFor(q => q.PeriodoAcademicoId)
            .NotEqual(Guid.Empty)
            .When(q => q.PeriodoAcademicoId.HasValue)
            .WithMessage("El periodo académico indicado no es válido.");

        RuleFor(q => q.BecaId)
            .NotEqual(Guid.Empty)
            .When(q => q.BecaId.HasValue)
            .WithMessage("La beca indicada no es válida.");

        RuleFor(q => q.PostulanteEstudianteId)
            .NotEqual(Guid.Empty)
            .When(q => q.PostulanteEstudianteId.HasValue)
            .WithMessage("El postulante indicado no es válido.");
    }
}

public sealed class ListarReportesAcademicosHandler
    : IQueryHandler<ListarReportesAcademicosQuery, PaginadoDto<ReporteAcademicoResumenDto>>
{
    private readonly IConsultasBeca _consultas;

    public ListarReportesAcademicosHandler(IConsultasBeca consultas)
    {
        _consultas = consultas ?? throw new ArgumentNullException(nameof(consultas));
    }

    public Task<PaginadoDto<ReporteAcademicoResumenDto>> HandleAsync(
        ListarReportesAcademicosQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var busqueda = string.IsNullOrWhiteSpace(query.Busqueda) ? null : query.Busqueda.Trim();
        EstadoReporteAcademico? estado =
            ParserCodigoEnum.TryParse<EstadoReporteAcademico>(query.Estado, out var parsed)
                ? parsed
                : null;

        var filtro = new FiltroListadoReportesAcademicos(
            busqueda,
            estado,
            query.ProgramaBecaId,
            query.PeriodoAcademicoId,
            query.BecaId,
            query.PostulanteEstudianteId,
            query.ProgramasPermitidos,
            query.Pagina,
            query.TamanoPagina);

        return _consultas.ListarReportesAcademicosAsync(filtro, cancellationToken);
    }
}
