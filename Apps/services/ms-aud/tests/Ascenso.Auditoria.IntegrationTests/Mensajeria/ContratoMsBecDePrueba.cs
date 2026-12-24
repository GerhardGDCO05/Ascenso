// Réplica mínima de los tipos que publica MS-BEC, con su mismo espacio de nombres,
// para verificar que MS-AUD reconoce el mensaje tal como lo envía el productor.
namespace Ascenso.Becas.Application.IntegracionEventos;

public sealed record class EventoIntegracion<T>
{
    public Guid EventId { get; init; }

    public DateTimeOffset OccurredAt { get; init; }

    public Guid CorrelationId { get; init; }

    public string Producer { get; init; } = string.Empty;

    public Guid AggregateId { get; init; }

    public int AggregateVersion { get; init; }

    public T Payload { get; init; } = default!;
}

public sealed record HechoHistorialBecario(Guid HistorialId,
    Guid PostulanteEstudianteId, Guid CadenaBecaId,
    Guid BecaId, Guid ProgramaBecaId, Guid PeriodoAcademicoId,
    string TipoEntidad, Guid EntidadReferenciaId, string? EstadoAnterior,
    string EstadoNuevo, Guid UsuarioAutorId, string MotivoJustificado,
    bool TieneJustificacionDetallada, Guid? AutorizacionOtpId,
    bool EstadoTerminalIrreversible);

public sealed record PausaBecaSolicitada(Guid PausaId, Guid BecaId,
    string TipoPausa, int DuracionPeriodosSolicitada,
    DateOnly FechaInicio, DateOnly FechaFinEstimada);

public sealed record PausaBecaAprobada(Guid PausaId, Guid BecaId,
    Guid SuspensionId, DateOnly FechaRevisionObligatoria);

public sealed record BecaReactivadaTrasPausa(Guid PausaId, Guid BecaId,
    Guid SuspensionId, Guid ReporteAcademicoId,
    Guid EvaluacionPermanenciaId);

public sealed record ReporteAcademicoEntregado(
    Guid ReporteAcademicoId, Guid BecaId, Guid PeriodoAcademicoId,
    DateOnly FechaLimitePeriodo, bool EntregaTardia);

public sealed record EvaluacionPermanenciaRegistrada(
    Guid EvaluacionPermanenciaId, Guid ReporteAcademicoId, Guid BecaId,
    bool CumpleCondiciones, string? ConsecuenciaRecomendada);

public sealed record ConsecuenciaPermanenciaAplicada(
    Guid EvaluacionPermanenciaId, Guid ReporteAcademicoId, Guid BecaId,
    string ConsecuenciaAplicada);
