namespace Ascenso.Postulaciones.Application.Convocatorias.DTOs;

public sealed record CriteriosElegibilidadConvocatoriaDto(
    decimal PromedioMinimo,
    int EdadMinima,
    int EdadMaxima,
    decimal TopeIngresoFamiliar,
    IReadOnlyList<Guid> UniversidadesPermitidasIds,
    IReadOnlyList<Guid> CarrerasPermitidasIds);

public sealed record DocumentoRequeridoConvocatoriaDto(
    Guid Id,
    string TipoDocumento,
    string Nombre,
    string? Descripcion,
    bool Obligatorio,
    IReadOnlyList<string> TiposMimePermitidos,
    int TamanioMaximoMb);

public sealed record ConvocatoriaAbiertaDto(
    Guid Id,
    Guid ProgramaBecaId,
    string Codigo,
    string Nombre,
    Guid PeriodoAcademicoId,
    DateTimeOffset FechaApertura,
    DateTimeOffset FechaCierre,
    DateTimeOffset FechaLimiteSubsanacionDocumentos,
    DateTimeOffset FechaInicioEvaluacion,
    DateTimeOffset FechaCierreEvaluacion,
    bool RequiereRevisionDocumentalPrevia,
    int CuposAsignados,
    CriteriosElegibilidadConvocatoriaDto CriteriosElegibilidad,
    IReadOnlyList<DocumentoRequeridoConvocatoriaDto> DocumentosRequeridos);

public sealed record ConvocatoriaPublicaDto(
    Guid Id,
    Guid ProgramaBecaId,
    string Codigo,
    string Nombre,
    Guid PeriodoAcademicoId,
    string Estado,
    bool AbiertaParaPostulacion,
    DateTimeOffset FechaApertura,
    DateTimeOffset FechaCierre,
    DateTimeOffset FechaLimiteSubsanacionDocumentos,
    DateTimeOffset FechaInicioEvaluacion,
    DateTimeOffset FechaCierreEvaluacion,
    bool RequiereRevisionDocumentalPrevia,
    int CuposAsignados,
    CriteriosElegibilidadConvocatoriaDto CriteriosElegibilidad,
    IReadOnlyList<DocumentoRequeridoConvocatoriaDto> DocumentosRequeridos,
    DateTimeOffset? FechaPublicacion);
