namespace Ascenso.Plataforma.Application.Comunicaciones.Comandos.NotificarAsignacionEvaluadores;

public sealed record AsignacionEvaluadorItem(
    Guid AsignacionEvaluacionId,
    Guid EvaluadorId,
    string CodigoExpediente);

public sealed record NotificarAsignacionEvaluadoresCommand(
    Guid ConvocatoriaId,
    Guid ProgramaBecaId,
    string NombrePrograma,
    DateOnly FechaLimiteEvaluacion,
    string Motivo,
    IReadOnlyList<AsignacionEvaluadorItem> Asignaciones);
