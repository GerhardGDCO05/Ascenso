using System.Text.Json.Serialization;
using Ascenso.Plataforma.Domain.Rbac.Eventos;

namespace Ascenso.Plataforma.Application.IntegracionEventos;

/// <summary>
/// Carga útil del evento <c>RolPermisosActualizado</c> publicado hacia MS-AUD (RF-35) sin secretos ni PII.
/// </summary>
public sealed record class RolPermisosActualizadoPayload
{
    public const string ProductorOficial = "ms-plt";
    public const string AccionAuditoriaEsperada = "REGISTRAR_AUDITORIA_ROL_PERMISOS";

    [JsonPropertyName("rolId")]
    public Guid RolId { get; init; }

    [JsonPropertyName("codigoRol")]
    public string CodigoRol { get; init; } = string.Empty;

    [JsonPropertyName("nombreRol")]
    public string NombreRol { get; init; } = string.Empty;

    [JsonPropertyName("tipoOperacion")]
    public string TipoOperacion { get; init; } = string.Empty;

    [JsonPropertyName("actorId")]
    public Guid ActorId { get; init; }

    [JsonPropertyName("permisosAntes")]
    public IReadOnlyList<string> PermisosAntes { get; init; } = [];

    [JsonPropertyName("permisosDespues")]
    public IReadOnlyList<string> PermisosDespues { get; init; } = [];

    [JsonPropertyName("permisosAgregados")]
    public IReadOnlyList<string> PermisosAgregados { get; init; } = [];

    [JsonPropertyName("permisosRevocados")]
    public IReadOnlyList<string> PermisosRevocados { get; init; } = [];

    [JsonPropertyName("requiereRevocacionSesiones")]
    public bool RequiereRevocacionSesiones { get; init; }

    [JsonPropertyName("fechaCambioUtc")]
    public DateTimeOffset FechaCambioUtc { get; init; }

    public static EventoIntegracion<RolPermisosActualizadoPayload> CrearSobreIntegracion(
        RolPermisosActualizadoEvento evento)
    {
        ArgumentNullException.ThrowIfNull(evento);

        return new EventoIntegracion<RolPermisosActualizadoPayload>
        {
            EventId = evento.EventId,
            OccurredAt = evento.FechaCambio,
            CorrelationId = evento.CorrelationId,
            Producer = ProductorOficial,
            AggregateId = evento.RolId,
            AggregateVersion = evento.VersionAgregado,
            AccionEsperada = AccionAuditoriaEsperada,
            Payload = new RolPermisosActualizadoPayload
            {
                RolId = evento.RolId,
                CodigoRol = evento.CodigoRol,
                NombreRol = evento.NombreRol,
                TipoOperacion = evento.TipoOperacion,
                ActorId = evento.ActorId,
                PermisosAntes = evento.PermisosAntes,
                PermisosDespues = evento.PermisosDespues,
                PermisosAgregados = evento.PermisosAgregados,
                PermisosRevocados = evento.PermisosRevocados,
                RequiereRevocacionSesiones = evento.RequiereRevocacionSesiones,
                FechaCambioUtc = evento.FechaCambio
            }
        };
    }
}
