using System.Text.Json.Serialization;
using Ascenso.Postulaciones.Application.IntegracionEventos;
using MassTransit;

namespace Ascenso.Postulaciones.Infrastructure.Adapters.Mensajeria.Contratos;

/// <summary>
/// Nombres compartidos de URNs y exchanges RabbitMQ para los eventos de integración del comité
/// publicados por <c>ms-postulaciones</c> y consumidos por <c>ms-plt</c> (RF-31 / INT-05, INT-13, INT-16).
/// </summary>
public static class RutasMensajeriaComite
{
    public const string UrnEvaluadoresAsignados = "ascenso:comite:evaluadores-asignados";
    public const string UrnEvaluacionCompletada = "ascenso:comite:evaluacion-completada";
    public const string UrnAsignacionDesasignadaPorConflicto = "ascenso:comite:asignacion-desasignada-conflicto";

    public const string ExchangeEvaluadoresAsignados = "ascenso-comite-evaluadores-asignados";
    public const string ExchangeEvaluacionCompletada = "ascenso-comite-evaluacion-completada";
    public const string ExchangeAsignacionDesasignadaPorConflicto = "ascenso-comite-asignacion-desasignada-conflicto";
}

/// <summary>
/// Sobre MassTransit cerrado para <c>EvaluadoresAsignadosAPostulacion</c> con URN independiente del namespace C#.
/// Mantiene exactamente el mismo esquema JSON que <see cref="EventoIntegracion{T}"/>.
/// </summary>
[MessageUrn(RutasMensajeriaComite.UrnEvaluadoresAsignados)]
public sealed record class EvaluadoresAsignadosAPostulacionMensaje
{
    [JsonPropertyName("eventId")]
    public Guid EventId { get; init; }

    [JsonPropertyName("occurredAt")]
    public DateTimeOffset OccurredAt { get; init; }

    [JsonPropertyName("correlationId")]
    public Guid CorrelationId { get; init; }

    [JsonPropertyName("producer")]
    public string Producer { get; init; } = string.Empty;

    [JsonPropertyName("aggregateId")]
    public Guid AggregateId { get; init; }

    [JsonPropertyName("aggregateVersion")]
    public int AggregateVersion { get; init; }

    [JsonPropertyName("accionEsperada")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? AccionEsperada { get; init; }

    [JsonPropertyName("payload")]
    public EvaluadoresAsignadosAPostulacionPayload Payload { get; init; } = default!;
}

/// <summary>
/// Sobre MassTransit cerrado para <c>EvaluacionCompletada</c> con URN independiente del namespace C#.
/// Mantiene exactamente el mismo esquema JSON que <see cref="EventoIntegracion{T}"/>.
/// </summary>
[MessageUrn(RutasMensajeriaComite.UrnEvaluacionCompletada)]
public sealed record class EvaluacionCompletadaMensaje
{
    [JsonPropertyName("eventId")]
    public Guid EventId { get; init; }

    [JsonPropertyName("occurredAt")]
    public DateTimeOffset OccurredAt { get; init; }

    [JsonPropertyName("correlationId")]
    public Guid CorrelationId { get; init; }

    [JsonPropertyName("producer")]
    public string Producer { get; init; } = string.Empty;

    [JsonPropertyName("aggregateId")]
    public Guid AggregateId { get; init; }

    [JsonPropertyName("aggregateVersion")]
    public int AggregateVersion { get; init; }

    [JsonPropertyName("accionEsperada")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? AccionEsperada { get; init; }

    [JsonPropertyName("payload")]
    public EvaluacionCompletadaPayload Payload { get; init; } = default!;
}

/// <summary>
/// Sobre MassTransit cerrado para <c>AsignacionEvaluacionDesasignadaPorConflicto</c> con URN independiente del namespace C#.
/// Mantiene exactamente el mismo esquema JSON que <see cref="EventoIntegracion{T}"/>.
/// </summary>
[MessageUrn(RutasMensajeriaComite.UrnAsignacionDesasignadaPorConflicto)]
public sealed record class AsignacionEvaluacionDesasignadaPorConflictoMensaje
{
    [JsonPropertyName("eventId")]
    public Guid EventId { get; init; }

    [JsonPropertyName("occurredAt")]
    public DateTimeOffset OccurredAt { get; init; }

    [JsonPropertyName("correlationId")]
    public Guid CorrelationId { get; init; }

    [JsonPropertyName("producer")]
    public string Producer { get; init; } = string.Empty;

    [JsonPropertyName("aggregateId")]
    public Guid AggregateId { get; init; }

    [JsonPropertyName("aggregateVersion")]
    public int AggregateVersion { get; init; }

    [JsonPropertyName("accionEsperada")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? AccionEsperada { get; init; }

    [JsonPropertyName("payload")]
    public AsignacionEvaluacionDesasignadaPorConflictoPayload Payload { get; init; } = default!;
}
