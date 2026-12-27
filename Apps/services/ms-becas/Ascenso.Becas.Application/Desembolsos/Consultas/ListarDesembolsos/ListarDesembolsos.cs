using Ascenso.Becas.Application.Desembolsos.Dtos;
using Ascenso.Becas.Application.Despacho;
using Ascenso.Becas.Application.Otorgamiento.Consultas;
using Ascenso.Becas.Application.Otorgamiento.Dtos;
using Ascenso.Becas.Application.Otorgamiento.Puertos;
using Ascenso.Becas.Domain.Enums;
using FluentValidation;

namespace Ascenso.Becas.Application.Desembolsos.Consultas.ListarDesembolsos;

/// <summary>
/// Consulta paginada y filtrada de cuotas de desembolso.
/// </summary>
public sealed record ListarDesembolsosQuery(
    string? Busqueda,
    string? Estado,
    Guid? ProgramaBecaId,
    Guid? PeriodoAcademicoId,
    Guid? BecaId,
    IReadOnlyCollection<Guid>? ProgramasPermitidos,
    int Pagina = 1,
    int TamanoPagina = 10) : IQuery<PaginadoDto<DesembolsoListadoDto>>;

public sealed class ListarDesembolsosValidator : AbstractValidator<ListarDesembolsosQuery>
{
    public const int LongitudMaximaBusqueda = 100;
    public const int TamanoPaginaMinimo = 1;
    public const int TamanoPaginaMaximo = 50;

    public ListarDesembolsosValidator()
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
            .Must(estado => ParserCodigoEnum.TryParse<EstadoDesembolso>(estado, out _))
            .When(q => !string.IsNullOrWhiteSpace(q.Estado))
            .WithMessage("El estado de desembolso indicado no es válido.");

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
    }
}

public sealed class ListarDesembolsosHandler
    : IQueryHandler<ListarDesembolsosQuery, PaginadoDto<DesembolsoListadoDto>>
{
    private readonly IConsultasBeca _consultas;

    public ListarDesembolsosHandler(IConsultasBeca consultas)
    {
        _consultas = consultas ?? throw new ArgumentNullException(nameof(consultas));
    }

    public Task<PaginadoDto<DesembolsoListadoDto>> HandleAsync(
        ListarDesembolsosQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var busqueda = string.IsNullOrWhiteSpace(query.Busqueda) ? null : query.Busqueda.Trim();
        EstadoDesembolso? estado = ParserCodigoEnum.TryParse<EstadoDesembolso>(query.Estado, out var parsed)
            ? parsed
            : null;

        var filtro = new FiltroListadoDesembolsos(
            busqueda,
            estado,
            query.ProgramaBecaId,
            query.PeriodoAcademicoId,
            query.BecaId,
            query.ProgramasPermitidos,
            query.Pagina,
            query.TamanoPagina);

        return _consultas.ListarDesembolsosAsync(filtro, cancellationToken);
    }
}
