using Ascenso.Becas.Domain.Enums;

namespace Ascenso.Becas.Application.Otorgamiento.Dtos;

/// <summary>
/// Criterios normalizados y alcance de seguridad para el listado paginado de becas.
/// </summary>
public sealed record FiltroListadoBecas(
    string? Busqueda,
    Guid? ProgramaBecaId,
    Guid? PeriodoAcademicoId,
    EstadoBeca? Estado,
    EstadoCompromiso? EstadoCompromiso,
    Guid? PostulanteEstudianteId,
    IReadOnlyCollection<Guid>? ProgramasPermitidos,
    int Pagina,
    int TamanoPagina);
