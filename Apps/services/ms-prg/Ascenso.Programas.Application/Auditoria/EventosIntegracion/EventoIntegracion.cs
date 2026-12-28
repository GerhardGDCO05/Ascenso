using System.Text.Json.Serialization;

namespace Ascenso.Contratos.Auditoria;

/// <summary>
/// Sobre común de eventos de integración consumidos por MS-AUD.
/// El espacio de nombres <c>Ascenso.Contratos.Auditoria</c> debe coincidir exactamente con el consumidor.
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

    [JsonPropertyName("version")]
    public int Version { get; init; } = 1;

    [JsonPropertyName("payload")]
    public T Payload { get; init; } = default!;
}
