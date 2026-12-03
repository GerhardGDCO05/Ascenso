using Ascenso.Postulaciones.Application.Convocatorias.DTOs;

namespace Ascenso.Postulaciones.Application.Borradores.DTOs;

public sealed record BorradorPostulacionResumenDto(
    Guid Id,
    Guid PostulanteId,
    Guid ConvocatoriaId,
    Guid ProgramaBecaId,
    Guid PeriodoAcademicoId,
    string Estado,
    DateTimeOffset FechaCreacion,
    DateTimeOffset FechaUltimaModificacion);

public sealed record BorradorPostulacionDto(
    Guid Id,
    Guid PostulanteId,
    Guid ConvocatoriaId,
    Guid ProgramaBecaId,
    Guid PeriodoAcademicoId,
    string Estado,
    DateTimeOffset FechaCreacion,
    DateTimeOffset FechaUltimaModificacion,
    IReadOnlyList<DocumentoRequeridoConvocatoriaDto> DocumentosRequeridos);

public sealed record ResultadoInicioBorradorDto(
    BorradorPostulacionDto Borrador,
    bool EsNuevo);
