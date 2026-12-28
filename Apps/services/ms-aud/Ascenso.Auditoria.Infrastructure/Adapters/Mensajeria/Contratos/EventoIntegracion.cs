using System.Text.Json.Serialization;

namespace Ascenso.Contratos.Auditoria;

/// <summary>
/// Sobre común de los eventos de integración de Ascenso (mismo formato que MS-BEC).
/// El espacio de nombres <c>Ascenso.Contratos.Auditoria</c> debe ser idéntico en
/// productores y consumidor para que MassTransit reconozca el tipo de mensaje.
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
    public int Version { get; init; }

    [JsonPropertyName("payload")]
    public T Payload { get; init; } = default!;
}
