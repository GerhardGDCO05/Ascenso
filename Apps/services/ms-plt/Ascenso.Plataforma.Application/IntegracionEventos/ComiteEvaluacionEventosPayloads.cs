using System.Text.Json.Serialization;

namespace Ascenso.Plataforma.Application.IntegracionEventos;

/// <summary>
/// Elemento individual de asignación dentro del evento <c>EvaluadoresAsignadosAPostulacion</c>.
/// No contiene datos personales del postulante (RN-PLT-05).
/// </summary>
public sealed record class AsignacionEvaluadorPayload
{
    [JsonPropertyName("asignacionEvaluacionId")]
    public Guid AsignacionEvaluacionId { get; init; }

    [JsonPropertyName("evaluadorId")]
    public Guid EvaluadorId { get; init; }

    [JsonPropertyName("codigoExpediente")]
    public string CodigoExpediente { get; init; } = string.Empty;
}

/// <summary>
/// Payload del evento de integración <c>EvaluadoresAsignadosAPostulacion</c> publicado por <c>MS-POS</c>.
/// </summary>
public sealed record class EvaluadoresAsignadosAPostulacionPayload
{
    public const string MotivoAsignacionInicial = "ASIGNACION_INICIAL";
    public const string MotivoReasignacionConflicto = "REASIGNACION_CONFLICTO";

    [JsonPropertyName("convocatoriaId")]
    public Guid ConvocatoriaId { get; init; }

    [JsonPropertyName("programaBecaId")]
    public Guid ProgramaBecaId { get; init; }

    [JsonPropertyName("nombrePrograma")]
    public string NombrePrograma { get; init; } = string.Empty;

    [JsonPropertyName("fechaLimiteEvaluacion")]
    public DateOnly FechaLimiteEvaluacion { get; init; }

    [JsonPropertyName("motivo")]
    public string Motivo { get; init; } = MotivoAsignacionInicial;

    [JsonPropertyName("asignaciones")]
    public IReadOnlyList<AsignacionEvaluadorPayload> Asignaciones { get; init; } = [];
}

/// <summary>
/// Payload del evento de integración <c>EvaluacionCompletada</c> publicado por <c>MS-POS</c>.
/// </summary>
public sealed record class EvaluacionCompletadaPayload
{
    [JsonPropertyName("asignacionEvaluacionId")]
    public Guid AsignacionEvaluacionId { get; init; }

    [JsonPropertyName("evaluadorId")]
    public Guid EvaluadorId { get; init; }
}

/// <summary>
/// Payload del evento de integración <c>AsignacionEvaluacionDesasignadaPorConflicto</c> publicado por <c>MS-POS</c>.
/// </summary>
public sealed record class AsignacionEvaluacionDesasignadaPorConflictoPayload
{
    [JsonPropertyName("asignacionEvaluacionId")]
    public Guid AsignacionEvaluacionId { get; init; }

    [JsonPropertyName("evaluadorId")]
    public Guid EvaluadorId { get; init; }
}
