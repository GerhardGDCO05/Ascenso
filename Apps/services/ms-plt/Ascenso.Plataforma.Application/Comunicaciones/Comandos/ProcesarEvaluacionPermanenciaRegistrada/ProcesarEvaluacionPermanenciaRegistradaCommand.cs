namespace Ascenso.Plataforma.Application.Comunicaciones.Comandos.ProcesarEvaluacionPermanenciaRegistrada;

/// <summary>
/// Comando para procesar idempotentemente el evento <c>EvaluacionPermanenciaRegistrada</c> de <c>MS-BEC</c>.
/// </summary>
public sealed record ProcesarEvaluacionPermanenciaRegistradaCommand(
    Guid EventId,
    Guid CorrelationId,
    Guid EvaluacionPermanenciaId,
    Guid ReporteAcademicoId,
    Guid BecaId,
    bool CumpleCondiciones,
    string? ConsecuenciaRecomendada,
    Guid? ProgramaBecaId = null);
