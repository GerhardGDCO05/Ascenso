namespace Ascenso.Programas.Application.Programas.EventosIntegracion;

public sealed record PresupuestoProgramaConfirmado(
    Guid EventId,
    Guid ProgramaBecaId,
    Guid ReservaId,
    Guid ReferenciaExternaId,
    string PeriodoAcademicoId,
    decimal MontoConfirmado,
    decimal PresupuestoEjecutadoResultante,
    decimal ComprometidoBecasActivasResultante,
    int CuposOcupadosResultantes,
    Guid CorrelationId,
    DateTimeOffset OccurredAt,
    decimal PresupuestoDisponibleResultante = 0.00m,
    string EstadoReserva = "ACTIVADA",
    int Version = 1);
