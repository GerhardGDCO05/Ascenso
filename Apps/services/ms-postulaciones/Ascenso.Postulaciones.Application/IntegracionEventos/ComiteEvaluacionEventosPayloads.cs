using System.Text.Json.Serialization;

namespace Ascenso.Postulaciones.Application.IntegracionEventos;

/// <summary>
/// Elemento individual de asignación dentro del evento <c>EvaluadoresAsignadosAPostulacion</c>.
/// No contiene datos personales ni socioeconómicos del postulante (RN-PLT-05).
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
/// Payload del evento de integración <c>EvaluadoresAsignadosAPostulacion</c> publicado hacia <c>MS-PLT</c> (INT-05 / INT-16).
/// </summary>
public sealed record class EvaluadoresAsignadosAPostulacionPayload
{
    public const string MotivoAsignacionInicial = "ASIGNACION_INICIAL";
    public const string MotivoReasignacionConflicto = "REASIGNACION_CONFLICTO";

    private static readonly TimeSpan _desfaseAmericaCaracas = TimeSpan.FromHours(-4);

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

    /// <summary>
    /// Convierte una marca de tiempo <see cref="DateTimeOffset"/> a la fecha calendario vigente
    /// en zona horaria <c>America/Caracas</c> (UTC-4), evitando desplazamientos por conversión a UTC.
    /// </summary>
    public static DateOnly ConvertirFechaLimiteCaracas(DateTimeOffset fechaLimiteEvaluacion)
        => DateOnly.FromDateTime(fechaLimiteEvaluacion.ToOffset(_desfaseAmericaCaracas).Date);

    /// <summary>
    /// Garantiza un código de expediente no vacío (≤ 40 caracteres), aplicando el identificador
    /// de la postulación en formato canónico (36 caracteres) como respaldo seguro.
    /// </summary>
    public static string NormalizarCodigoExpediente(string? codigoExpediente, Guid postulacionId)
        => string.IsNullOrWhiteSpace(codigoExpediente)
            ? postulacionId.ToString("D")
            : codigoExpediente.Trim();
}

/// <summary>
/// Payload del evento de integración <c>EvaluacionCompletada</c> publicado hacia <c>MS-PLT</c> (INT-13).
/// </summary>
public sealed record class EvaluacionCompletadaPayload
{
    [JsonPropertyName("asignacionEvaluacionId")]
    public Guid AsignacionEvaluacionId { get; init; }

    [JsonPropertyName("evaluadorId")]
    public Guid EvaluadorId { get; init; }
}

/// <summary>
/// Payload del evento de integración <c>AsignacionEvaluacionDesasignadaPorConflicto</c> publicado hacia <c>MS-PLT</c> (INT-16).
/// </summary>
public sealed record class AsignacionEvaluacionDesasignadaPorConflictoPayload
{
    [JsonPropertyName("asignacionEvaluacionId")]
    public Guid AsignacionEvaluacionId { get; init; }

    [JsonPropertyName("evaluadorId")]
    public Guid EvaluadorId { get; init; }
}
