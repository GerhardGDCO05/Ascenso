namespace Ascenso.Postulaciones.Application.Postulaciones.Comandos.OtorgarPostulacion;

public sealed record OtorgarPostulacionCommand(
    Guid PostulacionId,
    string? ClaveIdempotencia,
    Guid? CorrelacionId = null);
