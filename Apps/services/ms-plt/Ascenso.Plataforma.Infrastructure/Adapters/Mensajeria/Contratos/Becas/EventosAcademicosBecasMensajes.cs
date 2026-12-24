using System.Text.Json.Serialization;
using MassTransit;

namespace Ascenso.Plataforma.Infrastructure.Adapters.Mensajeria.Contratos.Becas;

/// <summary>
/// Nombres exactos de cola, intercambios RabbitMQ y URNs de <c>MS-BEC</c> para eventos de seguimiento académico.
/// </summary>
public static class RutasMensajeriaEventosAcademicosBecas
{
    public const string ColaEventosAcademicosBecas = "ms-plt.eventos-academicos-becas";

    public const string ExchangeReporteAcademicoEntregado = "Ascenso.Becas:ReporteAcademicoEntregado";
    public const string ExchangeAlertaReporteAcademicoTardio = "Ascenso.Becas:AlertaReporteAcademicoTardio";
    public const string ExchangeEvaluacionPermanenciaRegistrada = "Ascenso.Becas:EvaluacionPermanenciaRegistrada";
    public const string ExchangeConsecuenciaPermanenciaAplicada = "Ascenso.Becas:ConsecuenciaPermanenciaAplicada";

    public const string UrnReporteAcademicoEntregado =
        "Ascenso.Becas.Application.IntegracionEventos:EventoIntegracion[[Ascenso.Becas.Application.IntegracionEventos:ReporteAcademicoEntregado]]";

    public const string UrnAlertaReporteAcademicoTardio =
        "Ascenso.Becas.Application.IntegracionEventos:EventoIntegracion[[Ascenso.Becas.Application.IntegracionEventos:AlertaReporteAcademicoTardio]]";

    public const string UrnEvaluacionPermanenciaRegistrada =
        "Ascenso.Becas.Application.IntegracionEventos:EventoIntegracion[[Ascenso.Becas.Application.IntegracionEventos:EvaluacionPermanenciaRegistrada]]";

    public const string UrnConsecuenciaPermanenciaAplicada =
        "Ascenso.Becas.Application.IntegracionEventos:EventoIntegracion[[Ascenso.Becas.Application.IntegracionEventos:ConsecuenciaPermanenciaAplicada]]";

    public static readonly IReadOnlyList<string> ExchangesEventosAcademicos =
    [
        ExchangeReporteAcademicoEntregado,
        ExchangeAlertaReporteAcademicoTardio,
        ExchangeEvaluacionPermanenciaRegistrada,
        ExchangeConsecuenciaPermanenciaAplicada
    ];
}

/// <summary>
/// Sobre JSON canónico compatible con <c>EventoIntegracion&lt;T&gt;</c> publicado por <c>MS-BEC</c>.
/// </summary>
public abstract record class SobreEventoBecas<TPayload>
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
    public TPayload Payload { get; init; } = default!;
}

/// <summary>Copia local de <c>EventoIntegracion&lt;ReporteAcademicoEntregado&gt;</c> publicado por <c>MS-BEC</c>.</summary>
[MessageUrn(RutasMensajeriaEventosAcademicosBecas.UrnReporteAcademicoEntregado)]
public sealed record class ReporteAcademicoEntregadoMensaje : SobreEventoBecas<ReporteAcademicoEntregadoPayload>;

/// <summary>Copia local de <c>EventoIntegracion&lt;AlertaReporteAcademicoTardio&gt;</c> publicado por <c>MS-BEC</c>.</summary>
[MessageUrn(RutasMensajeriaEventosAcademicosBecas.UrnAlertaReporteAcademicoTardio)]
public sealed record class AlertaReporteAcademicoTardioMensaje : SobreEventoBecas<AlertaReporteAcademicoTardioPayload>;

/// <summary>Copia local de <c>EventoIntegracion&lt;EvaluacionPermanenciaRegistrada&gt;</c> publicado por <c>MS-BEC</c>.</summary>
[MessageUrn(RutasMensajeriaEventosAcademicosBecas.UrnEvaluacionPermanenciaRegistrada)]
public sealed record class EvaluacionPermanenciaRegistradaMensaje : SobreEventoBecas<EvaluacionPermanenciaRegistradaPayload>;

/// <summary>Copia local de <c>EventoIntegracion&lt;ConsecuenciaPermanenciaAplicada&gt;</c> publicado por <c>MS-BEC</c>.</summary>
[MessageUrn(RutasMensajeriaEventosAcademicosBecas.UrnConsecuenciaPermanenciaAplicada)]
public sealed record class ConsecuenciaPermanenciaAplicadaMensaje : SobreEventoBecas<ConsecuenciaPermanenciaAplicadaPayload>;

/// <summary>
/// Payload tolerante de <c>ReporteAcademicoEntregado</c>: <c>postulanteEstudianteId</c> es opcional.
/// </summary>
public sealed record ReporteAcademicoEntregadoPayload(
    [property: JsonPropertyName("reporteAcademicoId")] Guid ReporteAcademicoId,
    [property: JsonPropertyName("becaId")] Guid BecaId,
    [property: JsonPropertyName("periodoAcademicoId")] Guid PeriodoAcademicoId,
    [property: JsonPropertyName("fechaLimitePeriodo")] DateOnly FechaLimitePeriodo,
    [property: JsonPropertyName("entregaTardia")] bool EntregaTardia,
    [property: JsonPropertyName("postulanteEstudianteId")] Guid? PostulanteEstudianteId = null);

/// <summary>
/// Payload de <c>AlertaReporteAcademicoTardio</c> emitido por <c>MS-BEC</c> (RN-BEC-05).
/// </summary>
public sealed record AlertaReporteAcademicoTardioPayload(
    [property: JsonPropertyName("reporteAcademicoId")] Guid ReporteAcademicoId,
    [property: JsonPropertyName("becaId")] Guid BecaId,
    [property: JsonPropertyName("programaBecaId")] Guid ProgramaBecaId,
    [property: JsonPropertyName("periodoAcademicoId")] Guid PeriodoAcademicoId,
    [property: JsonPropertyName("fechaLimitePeriodo")] DateOnly FechaLimitePeriodo);

/// <summary>
/// Payload tolerante de <c>EvaluacionPermanenciaRegistrada</c>: <c>programaBecaId</c> es opcional.
/// </summary>
public sealed record EvaluacionPermanenciaRegistradaPayload(
    [property: JsonPropertyName("evaluacionPermanenciaId")] Guid EvaluacionPermanenciaId,
    [property: JsonPropertyName("reporteAcademicoId")] Guid ReporteAcademicoId,
    [property: JsonPropertyName("becaId")] Guid BecaId,
    [property: JsonPropertyName("cumpleCondiciones")] bool CumpleCondiciones,
    [property: JsonPropertyName("consecuenciaRecomendada")] string? ConsecuenciaRecomendada,
    [property: JsonPropertyName("programaBecaId")] Guid? ProgramaBecaId = null);

/// <summary>
/// Payload tolerante de <c>ConsecuenciaPermanenciaAplicada</c>: <c>postulanteEstudianteId</c> es opcional.
/// </summary>
public sealed record ConsecuenciaPermanenciaAplicadaPayload(
    [property: JsonPropertyName("evaluacionPermanenciaId")] Guid EvaluacionPermanenciaId,
    [property: JsonPropertyName("reporteAcademicoId")] Guid ReporteAcademicoId,
    [property: JsonPropertyName("becaId")] Guid BecaId,
    [property: JsonPropertyName("consecuenciaAplicada")] string ConsecuenciaAplicada,
    [property: JsonPropertyName("postulanteEstudianteId")] Guid? PostulanteEstudianteId = null);
