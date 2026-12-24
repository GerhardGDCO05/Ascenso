namespace Ascenso.Programas.Application.Convocatorias.EventosIntegracion;

/// <summary>
/// Evento de integración emitido cuando una convocatoria es cancelada.
/// </summary>
public sealed record ConvocatoriaCancelada(
    Guid EventId,
    Guid ConvocatoriaId,
    Guid ProgramaBecaId,
    string Codigo,
    string? Motivo,
    Guid CorrelationId,
    DateTimeOffset OccurredAt);
