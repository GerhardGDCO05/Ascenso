namespace Ascenso.Plataforma.Application.Comunicaciones.Comandos.ProcesarConsecuenciaPermanenciaAplicada;

/// <summary>
/// Comando para procesar idempotentemente el evento <c>ConsecuenciaPermanenciaAplicada</c> de <c>MS-BEC</c>.
/// </summary>
public sealed record ProcesarConsecuenciaPermanenciaAplicadaCommand(
    Guid EventId,
    Guid CorrelationId,
    Guid EvaluacionPermanenciaId,
    Guid ReporteAcademicoId,
    Guid BecaId,
    string ConsecuenciaAplicada,
    Guid? PostulanteEstudianteId = null);
