namespace Ascenso.Becas.Application.Otorgamiento.Dtos;

/// <summary>
/// Resumen de lectura de una oferta de beca para bandejas paginadas y portal estudiantil.
/// No expone nombres ni información bancaria sensible.
/// </summary>
public sealed record OfertaResumenDto(
    Guid OfertaId,
    Guid BecaId,
    string CodigoBeca,
    Guid PostulacionId,
    Guid PostulanteEstudianteId,
    string NumeroDocumentoEstudiante,
    Guid ProgramaBecaId,
    string? NombrePrograma,
    Guid PeriodoAcademicoId,
    string Estado,
    decimal MontoOfertaPorPeriodo,
    decimal MontoTotalEstimadoDuracion,
    int DuracionPeriodos,
    CondicionesPermanenciaDto CondicionesSnapshot,
    string UrlCartaPdf,
    DateTimeOffset FechaEmision,
    DateTimeOffset FechaVencimientoAceptacion,
    DateTimeOffset? FechaRespuesta,
    string? MotivoRechazoOAnulacion);
