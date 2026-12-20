namespace Ascenso.Postulaciones.Domain.Interfaces.Contratos;

/// <summary>
/// Información de una convocatoria abierta devuelta por el contrato interno de MS-PRG.
/// </summary>
public sealed record class ConvocatoriaAbiertaInformacion(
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
    CriteriosElegibilidadConvocatoria CriteriosElegibilidad,
    IReadOnlyList<DocumentoRequeridoConvocatoria> DocumentosRequeridos);
