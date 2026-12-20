namespace Ascenso.Plataforma.Application.Comunicaciones.Comandos.MarcarPlazoComiteCumplido;

public sealed record MarcarPlazoComiteCumplidoCommand(
    Guid AsignacionEvaluacionId,
    Guid EvaluadorId);
