using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Postulaciones.Agregados;

namespace Ascenso.Postulaciones.Domain.Interfaces.Contratos;

/// <summary>
/// Parámetros de filtrado y paginación para el listado de postulaciones del equipo interno.
/// </summary>
public sealed record class FiltroListadoPostulacionesEquipo(
    Guid? ConvocatoriaId,
    EstadoPostulacion? Estado,
    string? Busqueda,
    IReadOnlyCollection<Guid>? ProgramasAutorizados,
    int Pagina,
    int TamanioPagina);

/// <summary>
/// Proyección de una postulación combinada con datos clave de identificación del postulante.
/// </summary>
public sealed record class ItemPostulacionEquipo(
    Postulacion Postulacion,
    string NombresPostulante,
    string ApellidosPostulante,
    string DocumentoIdentidadPostulante,
    string CorreoPostulante);

/// <summary>
/// Resultado paginado del listado de postulaciones para revisión del equipo interno.
/// </summary>
public sealed record class ResultadoListadoPostulacionesEquipo(
    IReadOnlyList<ItemPostulacionEquipo> Elementos,
    int TotalElementos);
