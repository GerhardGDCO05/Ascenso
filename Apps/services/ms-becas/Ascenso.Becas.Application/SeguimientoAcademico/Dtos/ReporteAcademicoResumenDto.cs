using Ascenso.Becas.Domain.Enums;

namespace Ascenso.Becas.Application.SeguimientoAcademico.Dtos;

/// <summary>
/// Proyección resumida de un reporte académico con evaluación embebida cuando existe.
/// </summary>
public sealed record ReporteAcademicoResumenDto(
    Guid Id,
    Guid BecaId,
    string CodigoBeca,
    Guid PostulanteEstudianteId,
    string NumeroDocumentoEstudiante,
    Guid ProgramaBecaId,
    string? NombrePrograma,
    Guid PeriodoAcademicoId,
    decimal PromedioPeriodo,
    int MateriasAprobadas,
    int MateriasReprobadas,
    int MateriasCursando,
    int CreditosAprobados,
    int? HorasServicioCumplidas,
    string EstadoMatricula,
    string UrlComprobanteNotasFirebase,
    string HashComprobanteSha256,
    long TamanioComprobanteBytes,
    string TipoMimeComprobante,
    string FuenteEntrega,
    Guid UniversidadAliadaId,
    DateTimeOffset FechaEntrega,
    DateOnly FechaLimitePeriodo,
    bool EntregaTardia,
    string Estado,
    Guid? RevisadoPorUsuarioId,
    DateTimeOffset? FechaRevision,
    EvaluacionPermanenciaDto? Evaluacion);

/// <summary>
/// Criterios de filtrado y alcance para el listado paginado de reportes académicos.
/// </summary>
public sealed record FiltroListadoReportesAcademicos(
    string? Busqueda,
    EstadoReporteAcademico? Estado,
    Guid? ProgramaBecaId,
    Guid? PeriodoAcademicoId,
    Guid? BecaId,
    Guid? PostulanteEstudianteId,
    IReadOnlyCollection<Guid>? ProgramasPermitidos,
    int Pagina,
    int TamanoPagina);
