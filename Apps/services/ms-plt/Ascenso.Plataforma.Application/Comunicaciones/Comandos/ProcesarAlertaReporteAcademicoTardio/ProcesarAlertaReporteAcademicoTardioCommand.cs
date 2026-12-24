namespace Ascenso.Plataforma.Application.Comunicaciones.Comandos.ProcesarAlertaReporteAcademicoTardio;

/// <summary>
/// Comando para procesar idempotentemente el evento <c>AlertaReporteAcademicoTardio</c> de <c>MS-BEC</c> (RN-BEC-05).
/// </summary>
public sealed record ProcesarAlertaReporteAcademicoTardioCommand(
    Guid EventId,
    Guid CorrelationId,
    Guid ReporteAcademicoId,
    Guid BecaId,
    Guid ProgramaBecaId,
    Guid PeriodoAcademicoId,
    DateOnly FechaLimitePeriodo);
