namespace Ascenso.Auditoria.Application.Historial.Consultas.BuscarBecarios;

/// <summary>
/// Búsqueda administrativa de becas por programa y periodo académico (HU-28B).
/// </summary>
public sealed record BuscarBecariosQuery(
    Guid? ProgramaBecaId,
    Guid? PeriodoAcademicoId,
    Guid ConsultorId,
    IReadOnlyList<string> RolesConsultor,
    int Pagina = 1,
    int TamanoPagina = 20);
