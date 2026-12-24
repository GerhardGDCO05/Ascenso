using System.Text.Json.Serialization;
using MassTransit;

namespace Ascenso.Auditoria.Infrastructure.Adapters.Mensajeria.Contratos.Becas;

/// <summary>
/// Sobre común de los hitos de pausa y de seguimiento académico de MS-BEC (<c>docs/contratos/ms-bec/eventos.md</c>).
/// </summary>
public abstract record class SobrePausaBeca<TPayload>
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

    [JsonPropertyName("payload")]
    public TPayload Payload { get; init; } = default!;
}

/// <summary>Copia local de <c>EventoIntegracion&lt;PausaBecaSolicitada&gt;</c>.</summary>
[MessageUrn(TipoMensaje)]
public sealed record class PausaBecaSolicitadaMensaje : SobrePausaBeca<PausaBecaSolicitadaPayload>
{
    public const string TipoMensaje =
        "Ascenso.Becas.Application.IntegracionEventos:EventoIntegracion[[Ascenso.Becas.Application.IntegracionEventos:PausaBecaSolicitada]]";
}

/// <summary>Copia local de <c>EventoIntegracion&lt;PausaBecaAprobada&gt;</c>.</summary>
[MessageUrn(TipoMensaje)]
public sealed record class PausaBecaAprobadaMensaje : SobrePausaBeca<PausaBecaAprobadaPayload>
{
    public const string TipoMensaje =
        "Ascenso.Becas.Application.IntegracionEventos:EventoIntegracion[[Ascenso.Becas.Application.IntegracionEventos:PausaBecaAprobada]]";
}

/// <summary>Copia local de <c>EventoIntegracion&lt;BecaReactivadaTrasPausa&gt;</c>.</summary>
[MessageUrn(TipoMensaje)]
public sealed record class BecaReactivadaTrasPausaMensaje : SobrePausaBeca<BecaReactivadaTrasPausaPayload>
{
    public const string TipoMensaje =
        "Ascenso.Becas.Application.IntegracionEventos:EventoIntegracion[[Ascenso.Becas.Application.IntegracionEventos:BecaReactivadaTrasPausa]]";
}

/// <summary>Solicitud de pausa; sin motivo ni documento de soporte.</summary>
public sealed record PausaBecaSolicitadaPayload(
    [property: JsonPropertyName("pausaId")] Guid PausaId,
    [property: JsonPropertyName("becaId")] Guid BecaId,
    [property: JsonPropertyName("tipoPausa")] string TipoPausa,
    [property: JsonPropertyName("duracionPeriodosSolicitada")] int DuracionPeriodosSolicitada,
    [property: JsonPropertyName("fechaInicio")] DateOnly FechaInicio,
    [property: JsonPropertyName("fechaFinEstimada")] DateOnly FechaFinEstimada);

/// <summary>Aprobación de la pausa: la beca queda suspendida hasta la revisión obligatoria.</summary>
public sealed record PausaBecaAprobadaPayload(
    [property: JsonPropertyName("pausaId")] Guid PausaId,
    [property: JsonPropertyName("becaId")] Guid BecaId,
    [property: JsonPropertyName("suspensionId")] Guid SuspensionId,
    [property: JsonPropertyName("fechaRevisionObligatoria")] DateOnly FechaRevisionObligatoria);

/// <summary>Reactivación tras validar un reporte académico nuevo favorable.</summary>
public sealed record BecaReactivadaTrasPausaPayload(
    [property: JsonPropertyName("pausaId")] Guid PausaId,
    [property: JsonPropertyName("becaId")] Guid BecaId,
    [property: JsonPropertyName("suspensionId")] Guid SuspensionId,
    [property: JsonPropertyName("reporteAcademicoId")] Guid ReporteAcademicoId,
    [property: JsonPropertyName("evaluacionPermanenciaId")] Guid EvaluacionPermanenciaId);
