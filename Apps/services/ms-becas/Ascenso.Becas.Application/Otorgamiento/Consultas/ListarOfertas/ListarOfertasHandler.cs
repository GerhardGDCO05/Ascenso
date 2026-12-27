using Ascenso.Becas.Application.Despacho;
using Ascenso.Becas.Application.Otorgamiento.Dtos;
using Ascenso.Becas.Application.Otorgamiento.Puertos;
using Ascenso.Becas.Domain.Enums;

namespace Ascenso.Becas.Application.Otorgamiento.Consultas.ListarOfertas;

/// <summary>
/// Resuelve el listado paginado de ofertas de beca desde el modelo de lectura.
/// </summary>
public sealed class ListarOfertasHandler : IQueryHandler<ListarOfertasQuery, PaginadoDto<OfertaResumenDto>>
{
    private readonly IConsultasBeca _consultas;

    public ListarOfertasHandler(IConsultasBeca consultas)
    {
        _consultas = consultas ?? throw new ArgumentNullException(nameof(consultas));
    }

    public Task<PaginadoDto<OfertaResumenDto>> HandleAsync(
        ListarOfertasQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var busquedaNormalizada = string.IsNullOrWhiteSpace(query.Busqueda)
            ? null
            : query.Busqueda.Trim();

        EstadoOferta? estado = ParserCodigoEnum.TryParse<EstadoOferta>(query.Estado, out var estadoParseado)
            ? estadoParseado
            : null;

        var filtro = new FiltroListadoOfertas(
            busquedaNormalizada,
            query.ProgramaBecaId,
            query.PeriodoAcademicoId,
            estado,
            query.PostulanteEstudianteId,
            query.ProgramasPermitidos,
            query.Pagina,
            query.TamanoPagina);

        return _consultas.ListarOfertasAsync(filtro, cancellationToken);
    }
}
