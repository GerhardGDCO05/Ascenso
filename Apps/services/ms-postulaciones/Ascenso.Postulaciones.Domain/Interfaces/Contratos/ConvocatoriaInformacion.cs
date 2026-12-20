using Ascenso.Postulaciones.Domain.Enums;

namespace Ascenso.Postulaciones.Domain.Interfaces.Contratos;

/// <summary>
/// Detalle completo de una convocatoria consultada desde el contrato interno de MS-PRG.
/// </summary>
public sealed record class ConvocatoriaInformacion(
    Guid Id,
    Guid ProgramaBecaId,
    string Codigo,
    string Nombre,
    Guid PeriodoAcademicoId,
    EstadoConvocatoria Estado,
    DateTimeOffset FechaApertura,
    DateTimeOffset FechaCierre,
    DateTimeOffset FechaLimiteSubsanacionDocumentos,
    DateTimeOffset FechaInicioEvaluacion,
    DateTimeOffset FechaCierreEvaluacion,
    bool RequiereRevisionDocumentalPrevia,
    int CuposAsignados,
    CriteriosElegibilidadConvocatoria CriteriosElegibilidad,
    IReadOnlyList<DocumentoRequeridoConvocatoria> DocumentosRequeridos,
    DateTimeOffset? FechaPublicacion,
    DateTimeOffset FechaCreacion,
    DateTimeOffset FechaUltimaModificacion)
{
    public bool EsVisibleParaPostulantes()
        => Estado is EstadoConvocatoria.Publicada or EstadoConvocatoria.Cerrada;

    public bool EstaAbiertaEn(DateTimeOffset instante)
        => Estado == EstadoConvocatoria.Publicada
           && FechaApertura <= instante
           && instante <= FechaCierre;
}
