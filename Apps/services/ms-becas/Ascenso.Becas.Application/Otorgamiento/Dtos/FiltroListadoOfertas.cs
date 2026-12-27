using Ascenso.Becas.Domain.Enums;

namespace Ascenso.Becas.Application.Otorgamiento.Dtos;

/// <summary>
/// Criterios normalizados y alcance de seguridad para el listado paginado de ofertas de beca.
/// </summary>
public sealed record FiltroListadoOfertas(
    string? Busqueda,
    Guid? ProgramaBecaId,
    Guid? PeriodoAcademicoId,
    EstadoOferta? Estado,
    Guid? PostulanteEstudianteId,
    IReadOnlyCollection<Guid>? ProgramasPermitidos,
    int Pagina,
    int TamanoPagina);
