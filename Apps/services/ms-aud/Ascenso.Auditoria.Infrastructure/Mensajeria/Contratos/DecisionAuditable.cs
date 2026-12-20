using System.Text.Json.Serialization;

namespace Ascenso.Contratos.Auditoria;

/// <summary>
/// Decisión que cualquier microservicio publica para que MS-AUD la registre en la
/// bitácora inmutable (HU-35A). Documentado en <c>docs/contratos/ms-aud/eventos.md</c>.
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
