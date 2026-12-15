using System.Text.Json.Serialization;

namespace Ascenso.Postulaciones.Application.IntegracionEventos;

/// <summary>
/// Sobre común de eventos de integración publicados por MS-POS hacia RabbitMQ (DDD §6.1).
/// No contiene datos personales ni socioeconómicos sensibles: solo identificadores, estados y
/// metadatos técnicos para idempotencia (Idempotent Inbox) y trazabilidad.
/// </summary>
public sealed record class EventoIntegracion<T>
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
    public T Payload { get; init; } = default!;
}
