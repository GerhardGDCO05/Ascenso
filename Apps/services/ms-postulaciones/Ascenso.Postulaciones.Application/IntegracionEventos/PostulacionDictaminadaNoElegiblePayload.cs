using System.Text.Json.Serialization;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Postulaciones.Eventos;

namespace Ascenso.Postulaciones.Application.IntegracionEventos;

/// <summary>
/// Carga útil del evento de integración <c>PostulacionDictaminadaNoElegible</c> consumido por MS-PLT
/// para enviar notificación por correo e interna sin exponer montos ni datos familiares (RF-29 / DDD §6.1).
/// </summary>
public sealed record class PostulacionDictaminadaNoElegiblePayload
{
    public const string NombreProductor = "ms-postulaciones";
    public const string AccionNotificar = "NOTIFICAR_POSTULACION_NO_ELEGIBLE";

    [JsonPropertyName("postulacionId")]
    public Guid PostulacionId { get; init; }

    [JsonPropertyName("codigoPostulacion")]
    public string CodigoPostulacion { get; init; } = string.Empty;

    [JsonPropertyName("postulanteId")]
    public Guid PostulanteId { get; init; }

    [JsonPropertyName("convocatoriaId")]
    public Guid ConvocatoriaId { get; init; }

    [JsonPropertyName("causaNoElegibilidad")]
    public string CausaNoElegibilidad { get; init; } = string.Empty;

    [JsonPropertyName("codigosReglasIncumplidas")]
    public IReadOnlyList<string> CodigosReglasIncumplidas { get; init; } = [];

    [JsonPropertyName("resumenSinPii")]
    public string ResumenSinPii { get; init; } = string.Empty;

    [JsonPropertyName("urlAccion")]
    public string UrlAccion { get; init; } = string.Empty;

    [JsonPropertyName("permiteConsultaMensajeria")]
    public bool PermiteConsultaMensajeria { get; init; }

    [JsonPropertyName("urlCanalConsultas")]
    public string UrlCanalConsultas { get; init; } = string.Empty;

    [JsonPropertyName("fechaDictamenUtc")]
    public DateTimeOffset FechaDictamenUtc { get; init; }

    public static EventoIntegracion<PostulacionDictaminadaNoElegiblePayload> CrearSobreIntegracion(
        PostulacionDictaminadaNoElegibleEvento evento)
    {
        ArgumentNullException.ThrowIfNull(evento);

        var payload = new PostulacionDictaminadaNoElegiblePayload
        {
            PostulacionId = evento.PostulacionId,
            CodigoPostulacion = evento.CodigoPostulacion,
            PostulanteId = evento.PostulanteId,
            ConvocatoriaId = evento.ConvocatoriaId,
            CausaNoElegibilidad = evento.CausaNoElegibilidad.ACodigo(),
            CodigosReglasIncumplidas = evento.CodigosReglasIncumplidas
                .Select(c => c.ACodigo())
                .ToArray(),
            ResumenSinPii = evento.ResumenSinPii,
            UrlAccion = evento.UrlAccion,
            PermiteConsultaMensajeria = evento.PermiteConsultaMensajeria,
            UrlCanalConsultas = $"/postulaciones/{evento.PostulacionId}/consultas",
            FechaDictamenUtc = evento.FechaDictamen
        };

        return new EventoIntegracion<PostulacionDictaminadaNoElegiblePayload>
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
