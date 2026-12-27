using Ascenso.Becas.Application.Despacho;
using Ascenso.Becas.Application.Otorgamiento.Dtos;
using Ascenso.Becas.Application.Otorgamiento.Puertos;
using Ascenso.Becas.Domain.Enums;

namespace Ascenso.Becas.Application.Otorgamiento.Consultas.ListarBecas;

/// <summary>
/// Resuelve el listado paginado de becas desde el modelo de lectura.
/// </summary>
public sealed class ListarBecasHandler : IQueryHandler<ListarBecasQuery, PaginadoDto<BecaResumenDto>>
{
    private readonly IConsultasBeca _consultas;

    public ListarBecasHandler(IConsultasBeca consultas)
    {
        _consultas = consultas ?? throw new ArgumentNullException(nameof(consultas));
    }

    public Task<PaginadoDto<BecaResumenDto>> HandleAsync(
        ListarBecasQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var busquedaNormalizada = string.IsNullOrWhiteSpace(query.Busqueda)
            ? null
            : query.Busqueda.Trim();

        EstadoBeca? estado = ParserCodigoEnum.TryParse<EstadoBeca>(query.Estado, out var estadoParseado)
            ? estadoParseado
            : null;

        EstadoCompromiso? estadoCompromiso =
            ParserCodigoEnum.TryParse<EstadoCompromiso>(query.EstadoCompromiso, out var compromisoParseado)
                ? compromisoParseado
                : null;

        var filtro = new FiltroListadoBecas(
            busquedaNormalizada,
            query.ProgramaBecaId,
            query.PeriodoAcademicoId,
            estado,
            estadoCompromiso,
            query.PostulanteEstudianteId,
            query.ProgramasPermitidos,
            query.Pagina,
            query.TamanoPagina);

        return _consultas.ListarBecasAsync(filtro, cancellationToken);
    }
}
