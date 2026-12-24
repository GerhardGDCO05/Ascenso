using System.Text.Json.Serialization;
using Ascenso.Plataforma.Application.IntegracionEventos;
using Ascenso.Plataforma.Domain.SeguridadOtp.Eventos;
using MassTransit;

namespace Ascenso.Plataforma.Infrastructure.Adapters.Mensajeria.Contratos;

/// <summary>
/// Nombres de URN y exchange dedicados para eventos de seguridad OTP de MS-PLT.
/// </summary>
public static class RutasMensajeriaSeguridadOtp
{
    public const string UrnEventoSeguridadOtp = "Ascenso.Plataforma:EventoSeguridadOTP";
    public const string ExchangeEventoSeguridadOtp = "Ascenso.Plataforma:EventoSeguridadOTP";
}

/// <summary>
/// Sobre MassTransit cerrado para <c>EventoSeguridadOTP</c> sobre JSON canónico,
/// publicado en el exchange dedicado <c>Ascenso.Plataforma:EventoSeguridadOTP</c>.
/// Nunca expone el código OTP ni su hash.
/// </summary>
[MessageUrn(RutasMensajeriaSeguridadOtp.UrnEventoSeguridadOtp)]
public sealed record class EventoSeguridadOtpMensaje
{
    [JsonPropertyName("eventId")]
    public Guid EventId { get; init; }

    [JsonPropertyName("occurredAt")]
    public DateTimeOffset OccurredAt { get; init; }

    [JsonPropertyName("correlationId")]
    public Guid CorrelationId { get; init; }

    [JsonPropertyName("producer")]
    public string Producer { get; init; } = EventoSeguridadOtpPayload.ProductorOficial;

    [JsonPropertyName("aggregateId")]
    public Guid AggregateId { get; init; }

    [JsonPropertyName("aggregateVersion")]
    public int AggregateVersion { get; init; }

    [JsonPropertyName("payload")]
    public EventoSeguridadOtpPayload Payload { get; init; } = new();

    public static EventoSeguridadOtpMensaje CrearDesdeDominio(EventoSeguridadOtpRegistrado evento)
    {
        ArgumentNullException.ThrowIfNull(evento);

        return new EventoSeguridadOtpMensaje
        {
            EventId = evento.EventId,
            OccurredAt = evento.OccurredAt,
            CorrelationId = evento.CorrelationId,
            Producer = EventoSeguridadOtpPayload.ProductorOficial,
            AggregateId = evento.AutorizacionOtpId,
            AggregateVersion = evento.VersionAgregado,
            Payload = EventoSeguridadOtpPayload.DesdeDominio(evento)
        };
    }
}
