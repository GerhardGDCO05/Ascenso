using System.Text.Json.Serialization;
using MassTransit;

namespace Ascenso.Plataforma.Infrastructure.Adapters.Mensajeria.Contratos.Postulaciones;

/// <summary>
/// Cola, intercambios y URNs de <c>MS-POS</c> que alimentan las notificaciones de hitos del postulante
/// (RF-29 / HU-29A) y los plazos de subsanación documental (RF-30 / HU-30A). <c>MS-POS</c> declara los
/// intercambios con nombre explícito (<c>Ascenso.Postulaciones:*</c>); MS-PLT solo enlaza su cola.
/// </summary>
public static class RutasMensajeriaHitosPostulacion
{
    public const string ColaHitosPostulacion = "ms-plt.hitos-postulacion";

    public const string ExchangePostulacionRecibida = "Ascenso.Postulaciones:PostulacionRecibida";
    public const string ExchangeDocumentoRechazado = "Ascenso.Postulaciones:DocumentoPostulacionRechazado";
    public const string ExchangeDocumentoSubsanado = "Ascenso.Postulaciones:DocumentoPostulacionSubsanado";
    public const string ExchangeSubsanacionReabierta = "Ascenso.Postulaciones:SubsanacionDocumentalReabierta";
    public const string ExchangePostulacionElegible = "Ascenso.Postulaciones:PostulacionElegibleParaEvaluacion";
    public const string ExchangePostulacionNoElegible = "Ascenso.Postulaciones:PostulacionDictaminadaNoElegible";

    private const string Eventos = "Ascenso.Postulaciones.Domain.Postulaciones.Eventos:";

    public const string UrnPostulacionRecibida = Eventos + "PostulacionRecibidaEvento";
    public const string UrnDocumentoRechazado = Eventos + "DocumentoPostulacionRechazadoEvento";
    public const string UrnDocumentoSubsanado = Eventos + "DocumentoPostulacionSubsanadoEvento";
    public const string UrnSubsanacionReabierta = Eventos + "SubsanacionDocumentalReabiertaEvento";
    public const string UrnPostulacionElegible = Eventos + "PostulacionElegibleParaEvaluacionEvento";

    public const string UrnPostulacionNoElegible =
        "Ascenso.Postulaciones.Application.IntegracionEventos:EventoIntegracion[[Ascenso.Postulaciones.Application.IntegracionEventos:PostulacionDictaminadaNoElegiblePayload]]";

    public static readonly IReadOnlyList<string> Exchanges =
    [
        ExchangePostulacionRecibida,
        ExchangeDocumentoRechazado,
        ExchangeDocumentoSubsanado,
        ExchangeSubsanacionReabierta,
        ExchangePostulacionElegible,
        ExchangePostulacionNoElegible
    ];
}

/// <summary>Campos comunes de los eventos de dominio que <c>MS-POS</c> publica sin sobre.</summary>
public abstract record class EventoPostulacionMensaje
{
    [JsonPropertyName("eventId")]
    public Guid EventId { get; init; }

    [JsonPropertyName("correlationId")]
    public Guid CorrelationId { get; init; }

    [JsonPropertyName("postulacionId")]
    public Guid PostulacionId { get; init; }

    [JsonPropertyName("codigoPostulacion")]
    public string CodigoPostulacion { get; init; } = string.Empty;

    [JsonPropertyName("postulanteId")]
    public Guid PostulanteId { get; init; }
}

[MessageUrn(RutasMensajeriaHitosPostulacion.UrnPostulacionRecibida)]
public sealed record class PostulacionRecibidaMensaje : EventoPostulacionMensaje
{
    [JsonPropertyName("programaBecaId")]
    public Guid ProgramaBecaId { get; init; }

    [JsonPropertyName("periodoAcademicoId")]
    public Guid PeriodoAcademicoId { get; init; }
}

[MessageUrn(RutasMensajeriaHitosPostulacion.UrnDocumentoRechazado)]
public sealed record class DocumentoPostulacionRechazadoMensaje : EventoPostulacionMensaje
{
    [JsonPropertyName("documentoPostulacionId")]
    public Guid DocumentoPostulacionId { get; init; }

    [JsonPropertyName("motivoRechazo")]
    public string MotivoRechazo { get; init; } = string.Empty;

    [JsonPropertyName("fechaLimiteCorreccion")]
    public DateTimeOffset FechaLimiteCorreccion { get; init; }
}

[MessageUrn(RutasMensajeriaHitosPostulacion.UrnDocumentoSubsanado)]
public sealed record class DocumentoPostulacionSubsanadoMensaje : EventoPostulacionMensaje
{
    [JsonPropertyName("documentoPostulacionId")]
    public Guid DocumentoPostulacionId { get; init; }
}

[MessageUrn(RutasMensajeriaHitosPostulacion.UrnSubsanacionReabierta)]
public sealed record class SubsanacionDocumentalReabiertaMensaje : EventoPostulacionMensaje
{
    [JsonPropertyName("nuevaFechaLimiteCorreccion")]
    public DateTimeOffset NuevaFechaLimiteCorreccion { get; init; }

    [JsonPropertyName("documentosReabiertosIds")]
    public IReadOnlyList<Guid> DocumentosReabiertosIds { get; init; } = [];
}

[MessageUrn(RutasMensajeriaHitosPostulacion.UrnPostulacionElegible)]
public sealed record class PostulacionElegibleParaEvaluacionMensaje : EventoPostulacionMensaje;

/// <summary>Copia local de <c>EventoIntegracion&lt;PostulacionDictaminadaNoElegiblePayload&gt;</c> de <c>MS-POS</c>.</summary>
[MessageUrn(RutasMensajeriaHitosPostulacion.UrnPostulacionNoElegible)]
public sealed record class PostulacionDictaminadaNoElegibleMensaje
{
    [JsonPropertyName("eventId")]
    public Guid EventId { get; init; }

    [JsonPropertyName("correlationId")]
    public Guid CorrelationId { get; init; }

    [JsonPropertyName("payload")]
    public PostulacionDictaminadaNoElegiblePayload Payload { get; init; } = default!;
}

public sealed record PostulacionDictaminadaNoElegiblePayload(
    [property: JsonPropertyName("postulacionId")] Guid PostulacionId,
    [property: JsonPropertyName("codigoPostulacion")] string CodigoPostulacion,
    [property: JsonPropertyName("postulanteId")] Guid PostulanteId,
    [property: JsonPropertyName("resumenSinPii")] string? ResumenSinPii);
