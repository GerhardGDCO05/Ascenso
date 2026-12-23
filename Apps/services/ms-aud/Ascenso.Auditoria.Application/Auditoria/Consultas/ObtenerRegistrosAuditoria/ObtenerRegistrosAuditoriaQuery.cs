namespace Ascenso.Auditoria.Application.Auditoria.Consultas.ObtenerRegistrosAuditoria;

/// <summary>
/// Búsqueda paginada de la bitácora para Dirección y Auditoría Interna (HU-35B).
/// </summary>
public sealed record ObtenerRegistrosAuditoriaQuery(
    DateTimeOffset? Desde = null,
    DateTimeOffset? Hasta = null,
    Guid? PostulanteEstudianteId = null,
    Guid? BecaId = null,
    Guid? ProgramaBecaId = null,
    Guid? UsuarioAutorId = null,
    int Pagina = 1,
    int TamanoPagina = 20);

/// <summary>
/// Filtros ya validados que recibe el puerto de lectura.
/// </summary>
public sealed record FiltroRegistrosAuditoria(
    DateTimeOffset? Desde,
    DateTimeOffset? Hasta,
    Guid? PostulanteEstudianteId,
    Guid? BecaId,
    Guid? ProgramaBecaId,
    Guid? UsuarioAutorId);
