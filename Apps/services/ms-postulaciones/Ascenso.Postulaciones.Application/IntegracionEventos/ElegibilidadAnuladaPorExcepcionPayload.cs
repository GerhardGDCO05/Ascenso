using System.Text.Json.Serialization;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Postulaciones.Eventos;

namespace Ascenso.Postulaciones.Application.IntegracionEventos;

/// <summary>
/// Carga útil del evento de integración <c>ElegibilidadAnuladaPorExcepcion</c> consumido por
/// MS-AUD (auditoría inmutable RF-35) y MS-PLT (notificación al postulante RF-29 / DEC-09).
/// </summary>
public sealed record class ElegibilidadAnuladaPorExcepcionPayload
{
    public const string NombreProductor = "ms-postulaciones";
    public const string AccionNotificar = "NOTIFICAR_ELEGIBILIDAD_ANULADA_POR_EXCEPCION";

    [JsonPropertyName("postulacionId")]
    public Guid PostulacionId { get; init; }

    [JsonPropertyName("codigoPostulacion")]
    public string CodigoPostulacion { get; init; } = string.Empty;

    [JsonPropertyName("postulanteId")]
    public Guid PostulanteId { get; init; }

    [JsonPropertyName("convocatoriaId")]
    public Guid ConvocatoriaId { get; init; }

    [JsonPropertyName("verificacionElegibilidadId")]
    public Guid VerificacionElegibilidadId { get; init; }

    [JsonPropertyName("coordinadorAnuladorId")]
    public Guid CoordinadorAnuladorId { get; init; }

    [JsonPropertyName("justificacionAnulacion")]
    public string JustificacionAnulacion { get; init; } = string.Empty;

    [JsonPropertyName("estadoResultante")]
    public string EstadoResultante { get; init; } = string.Empty;

    [JsonPropertyName("urlAccion")]
    public string UrlAccion { get; init; } = string.Empty;

    [JsonPropertyName("fechaAnulacionUtc")]
    public DateTimeOffset FechaAnulacionUtc { get; init; }

    public static EventoIntegracion<ElegibilidadAnuladaPorExcepcionPayload> CrearSobreIntegracion(
        ElegibilidadAnuladaPorExcepcionEvento evento)
    {
        ArgumentNullException.ThrowIfNull(evento);

        var payload = new ElegibilidadAnuladaPorExcepcionPayload
        {
            PostulacionId = evento.PostulacionId,
            CodigoPostulacion = evento.CodigoPostulacion,
            PostulanteId = evento.PostulanteId,
            ConvocatoriaId = evento.ConvocatoriaId,
            VerificacionElegibilidadId = evento.VerificacionElegibilidadId,
            CoordinadorAnuladorId = evento.CoordinadorAnuladorId,
            JustificacionAnulacion = evento.JustificacionAnulacion,
            EstadoResultante = evento.EstadoResultante.ACodigo(),
            UrlAccion = evento.UrlAccion,
            FechaAnulacionUtc = evento.FechaAnulacion
        };

        return new EventoIntegracion<ElegibilidadAnuladaPorExcepcionPayload>
        {
            EventId = evento.EventId,
            OccurredAt = evento.OccurredAt,
            CorrelationId = evento.CorrelationId,
            Producer = NombreProductor,
            AggregateId = evento.PostulacionId,
            AggregateVersion = evento.VersionAgregado,
            AccionEsperada = AccionNotificar,
            Payload = payload
        };
    }
}
