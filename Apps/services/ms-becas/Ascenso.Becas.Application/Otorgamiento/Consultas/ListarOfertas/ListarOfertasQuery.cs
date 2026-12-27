using Ascenso.Becas.Application.Despacho;
using Ascenso.Becas.Application.Otorgamiento.Dtos;

namespace Ascenso.Becas.Application.Otorgamiento.Consultas.ListarOfertas;

/// <summary>
/// Consulta paginada y filtrada de ofertas de beca.
/// </summary>
public sealed record ListarOfertasQuery(
    string? Busqueda = null,
    Guid? ProgramaBecaId = null,
    Guid? PeriodoAcademicoId = null,
    string? Estado = null,
    Guid? PostulanteEstudianteId = null,
    IReadOnlyCollection<Guid>? ProgramasPermitidos = null,
    int Pagina = 1,
    int TamanoPagina = 10) : IQuery<PaginadoDto<OfertaResumenDto>>;
