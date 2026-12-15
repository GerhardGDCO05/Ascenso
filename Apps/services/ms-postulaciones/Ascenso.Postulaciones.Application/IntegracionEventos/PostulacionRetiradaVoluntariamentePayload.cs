using System.Text.Json.Serialization;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Postulaciones.Eventos;

namespace Ascenso.Postulaciones.Application.IntegracionEventos;

/// <summary>
/// Carga útil del evento de integración <c>PostulacionRetiradaVoluntariamente</c> consumido por
/// MS-AUD (auditoría inmutable y métricas históricas RF-35) y MS-PLT (notificación y cierre
/// de recordatorios pendientes en PlazoVigilado RF-29 / RF-30). Sin PII socioeconómica.
/// </summary>
public sealed record class PostulacionRetiradaVoluntariamentePayload
{
    public const string NombreProductor = "ms-postulaciones";
    public const string AccionNotificarYCerrarPlazos = "NOTIFICAR_RETIRO_POSTULACION_Y_CERRAR_PLAZOS";

    [JsonPropertyName("postulacionId")]
    public Guid PostulacionId { get; init; }

    [JsonPropertyName("codigoPostulacion")]
    public string CodigoPostulacion { get; init; } = string.Empty;

    [JsonPropertyName("postulanteId")]
    public Guid PostulanteId { get; init; }

    [JsonPropertyName("convocatoriaId")]
    public Guid ConvocatoriaId { get; init; }

    [JsonPropertyName("estadoAnterior")]
    public string EstadoAnterior { get; init; } = string.Empty;

    [JsonPropertyName("estadoActual")]
    public string EstadoActual { get; init; } = string.Empty;

    [JsonPropertyName("cerrarPlazosVigilados")]
    public bool CerrarPlazosVigilados { get; init; }

    [JsonPropertyName("fechaRetiroUtc")]
    public DateTimeOffset FechaRetiroUtc { get; init; }

    public static EventoIntegracion<PostulacionRetiradaVoluntariamentePayload> CrearSobreIntegracion(
        PostulacionRetiradaVoluntariamenteEvento evento)
    {
        ArgumentNullException.ThrowIfNull(evento);

        var payload = new PostulacionRetiradaVoluntariamentePayload
        {
            PostulacionId = evento.PostulacionId,
            CodigoPostulacion = evento.CodigoPostulacion,
            PostulanteId = evento.PostulanteId,
            ConvocatoriaId = evento.ConvocatoriaId,
            EstadoAnterior = evento.EstadoAnterior.ACodigo(),
            EstadoActual = EstadoPostulacion.Retirada.ACodigo(),
            CerrarPlazosVigilados = true,
            FechaRetiroUtc = evento.FechaRetiro
        };

        return new EventoIntegracion<PostulacionRetiradaVoluntariamentePayload>
        {
            EventId = evento.EventId,
            OccurredAt = evento.OccurredAt,
            CorrelationId = evento.CorrelationId,
            Producer = NombreProductor,
            AggregateId = evento.PostulacionId,
            AggregateVersion = evento.VersionAgregado,
            AccionEsperada = AccionNotificarYCerrarPlazos,
            Payload = payload
        };
    }
}
