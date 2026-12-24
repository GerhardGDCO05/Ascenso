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
    DateTimeOffset FechaUltimaModificacion,
    int Version = 1);

public sealed record DocumentoSoporteBorradorDto(
    Guid Id,
    Guid DocumentoRequeridoId,
    string NombreArchivoOriginal,
    string TipoMime,
    long TamanioBytes,
    string HashSha256,
    DateTimeOffset FechaCarga);

public sealed record UrlPrevisualizacionDocumentoDto(
    string Url,
    DateTimeOffset ExpiraEn);

public sealed record BorradorPostulacionDto(
    Guid Id,
    Guid PostulanteId,
    Guid ConvocatoriaId,
    Guid ProgramaBecaId,
    Guid PeriodoAcademicoId,
    string Estado,
    DateTimeOffset FechaCreacion,
    DateTimeOffset FechaUltimaModificacion,
    IReadOnlyList<DocumentoRequeridoConvocatoriaDto> DocumentosRequeridos,
    IReadOnlyList<DocumentoSoporteBorradorDto> DocumentosCargados,
    int ObligatoriosCargados,
    int TotalObligatorios,
    int Version = 1);

public sealed record ResultadoInicioBorradorDto(
    BorradorPostulacionDto Borrador,
    bool EsNuevo);
