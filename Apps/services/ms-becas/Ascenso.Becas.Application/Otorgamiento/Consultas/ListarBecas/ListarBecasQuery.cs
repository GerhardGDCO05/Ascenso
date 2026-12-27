using Ascenso.Becas.Application.Despacho;
using Ascenso.Becas.Application.Otorgamiento.Dtos;

namespace Ascenso.Becas.Application.Otorgamiento.Consultas.ListarBecas;

/// <summary>
/// Consulta paginada y filtrada de la cartera de becas.
/// </summary>
public sealed record ListarBecasQuery(
    string? Busqueda = null,
    Guid? ProgramaBecaId = null,
    Guid? PeriodoAcademicoId = null,
    string? Estado = null,
    string? EstadoCompromiso = null,
    Guid? PostulanteEstudianteId = null,
    IReadOnlyCollection<Guid>? ProgramasPermitidos = null,
    int Pagina = 1,
    int TamanoPagina = 10) : IQuery<PaginadoDto<BecaResumenDto>>;
