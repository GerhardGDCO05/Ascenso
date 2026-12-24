using System.Text.Json.Serialization;
using MassTransit;

namespace Ascenso.Auditoria.Infrastructure.Adapters.Mensajeria.Contratos.Becas;

/// <summary>
/// Copia local del contrato <c>EventoIntegracion&lt;HechoHistorialBecario&gt;</c> que publica
/// MS-BEC (<c>docs/contratos/ms-bec/eventos.md</c>). El <see cref="MessageUrnAttribute"/>
/// reproduce el tipo de mensaje del productor para que MassTransit lo reconozca sin
/// compartir ensamblados entre microservicios.
/// </summary>
[MessageUrn(TipoMensaje)]
public sealed record class HechoHistorialBecarioMensaje
{
    public const string TipoMensaje =
        "Ascenso.Becas.Application.IntegracionEventos:EventoIntegracion[[Ascenso.Becas.Application.IntegracionEventos:HechoHistorialBecario]]";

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
    public HechoHistorialBecarioPayload Payload { get; init; } = default!;
}

/// <summary>
/// Campos de <c>HechoHistorialBecario</c> (MS-BEC). No incluye datos personales.
/// </summary>
public sealed record HechoHistorialBecarioPayload(
    [property: JsonPropertyName("historialId")] Guid HistorialId,
    [property: JsonPropertyName("postulanteEstudianteId")] Guid PostulanteEstudianteId,
    [property: JsonPropertyName("cadenaBecaId")] Guid CadenaBecaId,
    [property: JsonPropertyName("becaId")] Guid BecaId,
    [property: JsonPropertyName("programaBecaId")] Guid ProgramaBecaId,
    [property: JsonPropertyName("periodoAcademicoId")] Guid PeriodoAcademicoId,
    [property: JsonPropertyName("tipoEntidad")] string TipoEntidad,
    [property: JsonPropertyName("entidadReferenciaId")] Guid EntidadReferenciaId,
    [property: JsonPropertyName("estadoAnterior")] string? EstadoAnterior,
    [property: JsonPropertyName("estadoNuevo")] string EstadoNuevo,
    [property: JsonPropertyName("usuarioAutorId")] Guid UsuarioAutorId,
    [property: JsonPropertyName("motivoJustificado")] string MotivoJustificado,
    [property: JsonPropertyName("tieneJustificacionDetallada")] bool TieneJustificacionDetallada,
    [property: JsonPropertyName("autorizacionOtpId")] Guid? AutorizacionOtpId,
    [property: JsonPropertyName("estadoTerminalIrreversible")] bool EstadoTerminalIrreversible);
