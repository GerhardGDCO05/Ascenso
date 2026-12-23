namespace Ascenso.Auditoria.Application.Reportes.Consultas.ObtenerPanelInstitucional;

/// <summary>
/// Panel consolidado de todos los programas, activos e históricos (HU-34A).
/// </summary>
public sealed record ObtenerPanelInstitucionalQuery(
    Guid? PeriodoAcademicoId = null,
    Guid? UniversidadAliadaId = null,
    Guid? CarreraId = null,
    Guid? ProgramaBecaId = null);
