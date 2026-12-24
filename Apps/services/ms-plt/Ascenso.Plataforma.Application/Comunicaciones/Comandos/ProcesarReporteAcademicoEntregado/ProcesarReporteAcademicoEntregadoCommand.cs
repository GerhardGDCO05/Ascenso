namespace Ascenso.Plataforma.Application.Comunicaciones.Comandos.ProcesarReporteAcademicoEntregado;

/// <summary>
/// Comando para procesar idempotentemente el evento <c>ReporteAcademicoEntregado</c> de <c>MS-BEC</c> (RN-PLT-06).
/// </summary>
public sealed record ProcesarReporteAcademicoEntregadoCommand(
    Guid EventId,
    Guid CorrelationId,
    Guid ReporteAcademicoId,
    Guid BecaId,
    Guid PeriodoAcademicoId,
    DateOnly FechaLimitePeriodo,
    bool EntregaTardia,
    Guid? PostulanteEstudianteId = null);
