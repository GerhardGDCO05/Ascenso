using Ascenso.Becas.Application.Despacho;
using Ascenso.Becas.Application.Otorgamiento.Consultas;
using Ascenso.Becas.Application.Otorgamiento.Dtos;
using Ascenso.Becas.Application.Otorgamiento.Puertos;
using Ascenso.Becas.Application.Pausas.Dtos;
using Ascenso.Becas.Domain.Enums;
using FluentValidation;

namespace Ascenso.Becas.Application.Pausas.Consultas.ListarPausas;

/// <summary>
/// Consulta paginada y filtrada de solicitudes de pausa o aplazamiento.
/// </summary>
public sealed record ListarPausasQuery(
    string? Busqueda,
    string? Estado,
    string? TipoPausa,
    Guid? ProgramaBecaId,
    Guid? BecaId,
    Guid? PostulanteEstudianteId,
    IReadOnlyCollection<Guid>? ProgramasPermitidos,
    int Pagina = 1,
    int TamanoPagina = 10) : IQuery<PaginadoDto<PausaResumenDto>>;

public sealed class ListarPausasValidator : AbstractValidator<ListarPausasQuery>
{
    public const int LongitudMaximaBusqueda = 100;
    public const int TamanoPaginaMinimo = 1;
    public const int TamanoPaginaMaximo = 50;

    public ListarPausasValidator()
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
            .Must(estado => ParserCodigoEnum.TryParse<EstadoPausa>(estado, out _))
            .When(q => !string.IsNullOrWhiteSpace(q.Estado))
            .WithMessage("El estado de pausa indicado no es válido.");

        RuleFor(q => q.TipoPausa)
            .Must(tipo => ParserCodigoEnum.TryParse<TipoPausa>(tipo, out _))
            .When(q => !string.IsNullOrWhiteSpace(q.TipoPausa))
            .WithMessage("El tipo de pausa indicado no es válido.");

        RuleFor(q => q.ProgramaBecaId)
            .NotEqual(Guid.Empty)
            .When(q => q.ProgramaBecaId.HasValue)
            .WithMessage("El programa de beca indicado no es válido.");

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

public sealed class ListarPausasHandler
    : IQueryHandler<ListarPausasQuery, PaginadoDto<PausaResumenDto>>
{
    private readonly IConsultasBeca _consultas;

    public ListarPausasHandler(IConsultasBeca consultas)
    {
        _consultas = consultas ?? throw new ArgumentNullException(nameof(consultas));
    }

    public Task<PaginadoDto<PausaResumenDto>> HandleAsync(
        ListarPausasQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var busqueda = string.IsNullOrWhiteSpace(query.Busqueda) ? null : query.Busqueda.Trim();
        EstadoPausa? estado = ParserCodigoEnum.TryParse<EstadoPausa>(query.Estado, out var estadoParsed)
            ? estadoParsed
            : null;
        TipoPausa? tipo = ParserCodigoEnum.TryParse<TipoPausa>(query.TipoPausa, out var tipoParsed)
            ? tipoParsed
            : null;

        var filtro = new FiltroListadoPausas(
            busqueda,
            estado,
            tipo,
            query.ProgramaBecaId,
            query.BecaId,
            query.PostulanteEstudianteId,
            query.ProgramasPermitidos,
            query.Pagina,
            query.TamanoPagina);

        return _consultas.ListarPausasAsync(filtro, cancellationToken);
    }
}
