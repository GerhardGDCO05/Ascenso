using Ascenso.Becas.Domain.Enums;

namespace Ascenso.Becas.Application.Pausas.Dtos;

/// <summary>
/// Proyección resumida de una solicitud de pausa o aplazamiento para bandejas paginadas.
/// </summary>
public sealed record PausaResumenDto(
    Guid PausaId,
    string NumeroSolicitud,
    Guid BecaId,
    string CodigoBeca,
    Guid PostulanteEstudianteId,
    string NumeroDocumentoEstudiante,
    Guid ProgramaBecaId,
    string? NombrePrograma,
    string TipoPausa,
    string Motivo,
    string? JustificacionDictamen,
    DateOnly FechaInicio,
    DateOnly FechaFinEstimada,
    DateOnly? FechaFinReal,
    DateOnly? FechaRevisionObligatoria,
    int DuracionPeriodosSolicitada,
    string Estado,
    string UrlSoportePdf,
    long TamanioDocumentoSoporteBytes,
    string? RequisitosReactivacion,
    Guid? SuspensionDesembolsoId,
    Guid? ReporteAcademicoReactivacionId,
    DateTimeOffset FechaSolicitud,
    DateTimeOffset? FechaAprobacion);

/// <summary>
/// Criterios de filtrado y alcance para el listado paginado de pausas y aplazamientos.
/// </summary>
public sealed record FiltroListadoPausas(
    string? Busqueda,
    EstadoPausa? Estado,
    TipoPausa? TipoPausa,
    Guid? ProgramaBecaId,
    Guid? BecaId,
    Guid? PostulanteEstudianteId,
    IReadOnlyCollection<Guid>? ProgramasPermitidos,
    int Pagina,
    int TamanoPagina);
