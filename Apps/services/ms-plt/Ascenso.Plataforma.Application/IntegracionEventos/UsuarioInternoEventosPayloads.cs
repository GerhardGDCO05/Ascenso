using System.Text.Json.Serialization;
using Ascenso.Plataforma.Application.Identidad.DTOs;
using Ascenso.Plataforma.Domain.Identidad.Eventos;

namespace Ascenso.Plataforma.Application.IntegracionEventos;

/// <summary>
/// Carga útil del evento <c>UsuarioInternoCreado</c> publicado sin secretos hacia mensajería (bienvenida 2FA) y MS-AUD.
/// </summary>
public sealed record class UsuarioInternoCreadoPayload
{
    public const string ProductorOficial = "ms-plt";
    public const string AccionEsperadaBienvenidaYAuditoria = "NOTIFICAR_BIENVENIDA_Y_AUDITAR_USUARIO_INTERNO";

    [JsonPropertyName("usuarioId")]
    public Guid UsuarioId { get; init; }

    [JsonPropertyName("personaId")]
    public Guid PersonaId { get; init; }

    [JsonPropertyName("emailLogin")]
    public string EmailLogin { get; init; } = string.Empty;

    [JsonPropertyName("nombres")]
    public string Nombres { get; init; } = string.Empty;

    [JsonPropertyName("apellidos")]
    public string Apellidos { get; init; } = string.Empty;

    [JsonPropertyName("tipoUsuario")]
    public string TipoUsuario { get; init; } = string.Empty;

    [JsonPropertyName("estado")]
    public string Estado { get; init; } = string.Empty;

    [JsonPropertyName("requiere2FA")]
    public bool Requiere2FA { get; init; }

    [JsonPropertyName("rolesCodigos")]
    public IReadOnlyList<string> RolesCodigos { get; init; } = [];

    [JsonPropertyName("programaIds")]
    public IReadOnlyList<Guid> ProgramaIds { get; init; } = [];

    [JsonPropertyName("actorId")]
    public Guid ActorId { get; init; }

    [JsonPropertyName("fechaRegistroUtc")]
    public DateTimeOffset FechaRegistroUtc { get; init; }

    public static EventoIntegracion<UsuarioInternoCreadoPayload> CrearSobreIntegracion(
        UsuarioInternoCreadoEvento evento)
    {
        ArgumentNullException.ThrowIfNull(evento);

        return new EventoIntegracion<UsuarioInternoCreadoPayload>
        {
            EventId = evento.EventId,
            OccurredAt = evento.FechaRegistroUtc,
            CorrelationId = evento.CorrelationId,
            Producer = ProductorOficial,
            AggregateId = evento.UsuarioId,
            AggregateVersion = 1,
            AccionEsperada = AccionEsperadaBienvenidaYAuditoria,
            Payload = new UsuarioInternoCreadoPayload
            {
                UsuarioId = evento.UsuarioId,
                PersonaId = evento.PersonaId,
                EmailLogin = evento.EmailLogin,
                Nombres = evento.Nombres,
                Apellidos = evento.Apellidos,
                TipoUsuario = UsuarioInternoMapeador.FormatearTipoUsuario(evento.TipoUsuario),
                Estado = UsuarioInternoMapeador.FormatearEstadoUsuario(evento.Estado),
                Requiere2FA = evento.Requiere2FA,
                RolesCodigos = evento.RolesCodigos,
                ProgramaIds = evento.ProgramaIds,
                ActorId = evento.ActorId,
                FechaRegistroUtc = evento.FechaRegistroUtc
            }
        };
    }
}

/// <summary>
/// Carga útil del evento <c>UsuarioInternoRolesActualizados</c> publicado hacia MS-AUD (RF-35).
/// </summary>
public sealed record class UsuarioInternoRolesActualizadosPayload
{
    public const string AccionEsperadaAuditoria = "REGISTRAR_AUDITORIA_ASIGNACIONES_USUARIO";

    [JsonPropertyName("usuarioId")]
    public Guid UsuarioId { get; init; }

    [JsonPropertyName("emailLogin")]
    public string EmailLogin { get; init; } = string.Empty;

    [JsonPropertyName("requiere2FA")]
    public bool Requiere2FA { get; init; }

    [JsonPropertyName("rolesAntes")]
    public IReadOnlyList<string> RolesAntes { get; init; } = [];

    [JsonPropertyName("rolesDespues")]
    public IReadOnlyList<string> RolesDespues { get; init; } = [];

    [JsonPropertyName("programasAntes")]
    public IReadOnlyList<Guid> ProgramasAntes { get; init; } = [];

    [JsonPropertyName("programasDespues")]
    public IReadOnlyList<Guid> ProgramasDespues { get; init; } = [];

    [JsonPropertyName("requiereRevocacionSesiones")]
    public bool RequiereRevocacionSesiones { get; init; }

    [JsonPropertyName("actorId")]
    public Guid ActorId { get; init; }

    [JsonPropertyName("fechaCambioUtc")]
    public DateTimeOffset FechaCambioUtc { get; init; }

    public static EventoIntegracion<UsuarioInternoRolesActualizadosPayload> CrearSobreIntegracion(
        UsuarioInternoRolesActualizadosEvento evento)
    {
        ArgumentNullException.ThrowIfNull(evento);

        return new EventoIntegracion<UsuarioInternoRolesActualizadosPayload>
        {
            EventId = evento.EventId,
            OccurredAt = evento.FechaCambioUtc,
            CorrelationId = evento.CorrelationId,
            Producer = UsuarioInternoCreadoPayload.ProductorOficial,
            AggregateId = evento.UsuarioId,
            AggregateVersion = evento.VersionAgregado,
            AccionEsperada = AccionEsperadaAuditoria,
            Payload = new UsuarioInternoRolesActualizadosPayload
            {
                UsuarioId = evento.UsuarioId,
                EmailLogin = evento.EmailLogin,
                Requiere2FA = evento.Requiere2FA,
                RolesAntes = evento.RolesAntes,
                RolesDespues = evento.RolesDespues,
                ProgramasAntes = evento.ProgramasAntes,
                ProgramasDespues = evento.ProgramasDespues,
                RequiereRevocacionSesiones = evento.RequiereRevocacionSesiones,
                ActorId = evento.ActorId,
                FechaCambioUtc = evento.FechaCambioUtc
            }
        };
    }
}

/// <summary>
/// Carga útil del evento <c>UsuarioInternoDesactivado</c> publicado hacia MS-AUD (RF-35).
/// </summary>
public sealed record class UsuarioInternoDesactivadoPayload
{
    public const string AccionEsperadaAuditoria = "REGISTRAR_AUDITORIA_DESACTIVACION_USUARIO";

    [JsonPropertyName("usuarioId")]
    public Guid UsuarioId { get; init; }

    [JsonPropertyName("keycloakSubjectId")]
    public string? KeycloakSubjectId { get; init; }

    [JsonPropertyName("emailLogin")]
    public string EmailLogin { get; init; } = string.Empty;

    [JsonPropertyName("motivo")]
    public string? Motivo { get; init; }

    [JsonPropertyName("actorId")]
    public Guid ActorId { get; init; }

    [JsonPropertyName("fechaDesactivacionUtc")]
    public DateTimeOffset FechaDesactivacionUtc { get; init; }

    public static EventoIntegracion<UsuarioInternoDesactivadoPayload> CrearSobreIntegracion(
        UsuarioInternoDesactivadoEvento evento)
    {
        ArgumentNullException.ThrowIfNull(evento);

        return new EventoIntegracion<UsuarioInternoDesactivadoPayload>
        {
            EventId = evento.EventId,
            OccurredAt = evento.FechaDesactivacionUtc,
            CorrelationId = evento.CorrelationId,
            Producer = UsuarioInternoCreadoPayload.ProductorOficial,
            AggregateId = evento.UsuarioId,
            AggregateVersion = evento.VersionAgregado,
            AccionEsperada = AccionEsperadaAuditoria,
            Payload = new UsuarioInternoDesactivadoPayload
            {
                UsuarioId = evento.UsuarioId,
                KeycloakSubjectId = evento.KeycloakSubjectId,
                EmailLogin = evento.EmailLogin,
                Motivo = evento.Motivo,
                ActorId = evento.ActorId,
                FechaDesactivacionUtc = evento.FechaDesactivacionUtc
            }
        };
    }
}

/// <summary>
/// Carga útil del evento <c>UsuarioInternoActivado</c> publicado hacia MS-AUD (RF-35).
/// </summary>
public sealed record class UsuarioInternoActivadoPayload
{
    public const string AccionEsperadaAuditoria = "REGISTRAR_AUDITORIA_ACTIVACION_USUARIO";

    [JsonPropertyName("usuarioId")]
    public Guid UsuarioId { get; init; }

    [JsonPropertyName("keycloakSubjectId")]
    public string? KeycloakSubjectId { get; init; }

    [JsonPropertyName("emailLogin")]
    public string EmailLogin { get; init; } = string.Empty;

    [JsonPropertyName("estadoAnterior")]
    public string EstadoAnterior { get; init; } = string.Empty;

    [JsonPropertyName("actorId")]
    public Guid ActorId { get; init; }

    [JsonPropertyName("fechaActivacionUtc")]
    public DateTimeOffset FechaActivacionUtc { get; init; }

    public static EventoIntegracion<UsuarioInternoActivadoPayload> CrearSobreIntegracion(
        UsuarioInternoActivadoEvento evento)
    {
        ArgumentNullException.ThrowIfNull(evento);

        return new EventoIntegracion<UsuarioInternoActivadoPayload>
        {
            EventId = evento.EventId,
            OccurredAt = evento.FechaActivacionUtc,
            CorrelationId = evento.CorrelationId,
            Producer = UsuarioInternoCreadoPayload.ProductorOficial,
            AggregateId = evento.UsuarioId,
            AggregateVersion = evento.VersionAgregado,
            AccionEsperada = AccionEsperadaAuditoria,
            Payload = new UsuarioInternoActivadoPayload
            {
                UsuarioId = evento.UsuarioId,
                KeycloakSubjectId = evento.KeycloakSubjectId,
                EmailLogin = evento.EmailLogin,
                EstadoAnterior = UsuarioInternoMapeador.FormatearEstadoUsuario(evento.EstadoAnterior),
                ActorId = evento.ActorId,
                FechaActivacionUtc = evento.FechaActivacionUtc
            }
        };
    }
}
