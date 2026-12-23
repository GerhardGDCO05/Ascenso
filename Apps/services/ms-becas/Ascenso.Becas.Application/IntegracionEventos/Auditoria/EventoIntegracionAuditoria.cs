using System.Text.Json.Serialization;

namespace Ascenso.Contratos.Auditoria;

/// <summary>
/// Sobre común de integración hacia <c>MS-AUD</c> (<c>docs/contratos/ms-aud/eventos.md</c>).
/// Declarado en <c>Ascenso.Contratos.Auditoria</c> para reconocimiento de MassTransit sin
/// compartir ensamblados entre microservicios.
/// </summary>
public sealed record class EventoIntegracion<TPayload>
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

/// <summary>
/// Decisión auditable que <c>MS-BEC</c> publica hacia <c>MS-AUD</c> (<c>RF-35</c>).
/// </summary>
public sealed record class DecisionAuditable
{
    [JsonPropertyName("tipoAccion")]
    public string TipoAccion { get; init; } = string.Empty;

    [JsonPropertyName("fechaHoraDecision")]
    public DateTimeOffset FechaHoraDecision { get; init; }

    [JsonPropertyName("usuarioAutorId")]
    public Guid UsuarioAutorId { get; init; }

    [JsonPropertyName("rolAutor")]
    public string RolAutor { get; init; } = string.Empty;

    [JsonPropertyName("nombreAutor")]
    public string NombreAutor { get; init; } = string.Empty;

    [JsonPropertyName("entidadAfectada")]
    public string EntidadAfectada { get; init; } = string.Empty;

    [JsonPropertyName("idEntidadAfectada")]
    public Guid IdEntidadAfectada { get; init; }

    [JsonPropertyName("estadoAnterior")]
    public string? EstadoAnterior { get; init; }

    [JsonPropertyName("estadoNuevo")]
    public string EstadoNuevo { get; init; } = string.Empty;

    [JsonPropertyName("motivoJustificado")]
    public string MotivoJustificado { get; init; } = string.Empty;

    [JsonPropertyName("postulanteEstudianteId")]
    public Guid? PostulanteEstudianteId { get; init; }

    [JsonPropertyName("becaId")]
    public Guid? BecaId { get; init; }

    [JsonPropertyName("programaBecaId")]
    public Guid? ProgramaBecaId { get; init; }

    [JsonPropertyName("operacionCriticaConOtp")]
    public bool OperacionCriticaConOtp { get; init; }
}

/// <summary>
/// Hecho de negocio sin PII que <c>MS-BEC</c> publica para la reportería institucional
/// de <c>MS-AUD</c> (<c>RF-34</c>, <c>RN-AUD-02</c>).
/// </summary>
public sealed record HechoReportable(
    [property: JsonPropertyName("tipoHecho")] string TipoHecho,
    [property: JsonPropertyName("programaBecaId")] Guid ProgramaBecaId,
    [property: JsonPropertyName("periodoAcademicoId")] Guid PeriodoAcademicoId,
    [property: JsonPropertyName("universidadAliadaId")] Guid? UniversidadAliadaId,
    [property: JsonPropertyName("carreraId")] Guid? CarreraId,
    [property: JsonPropertyName("postulanteEstudianteId")] Guid? PostulanteEstudianteId,
    [property: JsonPropertyName("becaId")] Guid? BecaId,
    [property: JsonPropertyName("monto")] decimal? Monto,
    [property: JsonPropertyName("moneda")] string? Moneda,
    [property: JsonPropertyName("donanteId")] Guid? DonanteId = null,
    [property: JsonPropertyName("rangoIngresoFamiliar")] string? RangoIngresoFamiliar = null,
    [property: JsonPropertyName("promedioAcademico")] decimal? PromedioAcademico = null);
