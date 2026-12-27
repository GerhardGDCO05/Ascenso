using Ascenso.Becas.Domain.Enums;

namespace Ascenso.Becas.Application.Renovacion.Dtos;

/// <summary>
/// Proyección resumida de una solicitud de renovación para bandejas paginadas.
/// </summary>
public sealed record RenovacionResumenDto(
    Guid Id,
    Guid BecaId,
    string CodigoBeca,
    Guid PostulanteEstudianteId,
    string NumeroDocumentoEstudiante,
    Guid ProgramaBecaId,
    string? NombrePrograma,
    Guid PeriodoOrigenId,
    Guid PeriodoSolicitadoId,
    DateTimeOffset FechaSolicitud,
    DateOnly FechaLimiteVentanaRenovacion,
    bool CumpleRendimientoAcademico,
    bool TienePresupuestoDisponible,
    string Estado,
    decimal MontoSolicitado,
    decimal MontoReservadoRenovacion,
    Guid? ReservaPresupuestoId,
    string? MotivoDecision,
    DateTimeOffset? FechaDecision);

/// <summary>
/// Criterios de filtrado y alcance para el listado paginado de renovaciones.
/// </summary>
public sealed record FiltroListadoRenovaciones(
    string? Busqueda,
    EstadoRenovacion? Estado,
    Guid? ProgramaBecaId,
    Guid? PeriodoAcademicoId,
    Guid? BecaId,
    Guid? PostulanteEstudianteId,
    IReadOnlyCollection<Guid>? ProgramasPermitidos,
    int Pagina,
    int TamanoPagina);
