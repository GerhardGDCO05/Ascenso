namespace Ascenso.Auditoria.Application.Indicadores.Consultas.ObtenerIndicadoresDireccion;

/// <summary>
/// Consulta del panel de indicadores para Dirección con filtros opcionales (RF-40 / HU 40.1).
/// </summary>
public sealed record ObtenerIndicadoresDireccionQuery(
    Guid? PeriodoAcademicoId = null,
    Guid? ProgramaBecaId = null,
    string? Moneda = null);
