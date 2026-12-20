namespace Ascenso.Postulaciones.Domain.Interfaces.Contratos;

/// <summary>
/// Criterios de elegibilidad específicos configurados para una convocatoria.
/// </summary>
public sealed record class CriteriosElegibilidadConvocatoria(
    decimal PromedioMinimo,
    int EdadMinima,
    int EdadMaxima,
    decimal TopeIngresoFamiliar,
    IReadOnlyList<Guid> UniversidadesPermitidasIds,
    IReadOnlyList<Guid> CarrerasPermitidasIds);
