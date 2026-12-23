namespace Ascenso.Auditoria.Application.Historial.Consultas.ObtenerHistorialIntegral;

/// <summary>
/// Consulta administrativa del historial de una persona (HU-28B). El consultor y
/// sus roles salen del token y se registran como constancia de acceso.
/// </summary>
public sealed record ObtenerHistorialIntegralQuery(
    Guid PostulanteEstudianteId,
    Guid ConsultorId,
    IReadOnlyList<string> RolesConsultor,
    Guid? PeriodoAcademicoId = null,
    int Pagina = 1,
    int TamanoPagina = 50);
