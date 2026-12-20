using System.Text.Json.Serialization;
using Ascenso.Plataforma.Domain.Calendario.Enums;
using Ascenso.Plataforma.Domain.Calendario.Eventos;

namespace Ascenso.Plataforma.Application.IntegracionEventos;

/// <summary>
/// Fotografía serializable de un periodo académico para eventos de integración (RF-35 / RF-38).
/// </summary>
public sealed record class SnapshotPeriodoPayload
{
    [JsonPropertyName("codigo")]
    public string Codigo { get; init; } = string.Empty;

    [JsonPropertyName("nombre")]
    public string Nombre { get; init; } = string.Empty;

    [JsonPropertyName("ordenSecuencia")]
    public int OrdenSecuencia { get; init; }

    [JsonPropertyName("fechaInicio")]
    public DateOnly FechaInicio { get; init; }

    [JsonPropertyName("fechaFin")]
    public DateOnly FechaFin { get; init; }

    [JsonPropertyName("estado")]
    public string Estado { get; init; } = string.Empty;

    [JsonPropertyName("esActual")]
    public bool EsActual { get; init; }

    public static SnapshotPeriodoPayload DesdeDominio(SnapshotPeriodoAcademico snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        return new SnapshotPeriodoPayload
        {
            Codigo = snapshot.Codigo,
            Nombre = snapshot.Nombre,
            OrdenSecuencia = snapshot.OrdenSecuencia,
            FechaInicio = snapshot.FechaInicio,
            FechaFin = snapshot.FechaFin,
            Estado = snapshot.Estado.ACodigo(),
            EsActual = snapshot.EsActual
        };
    }
}

/// <summary>
/// Carga útil del evento de integración <c>PeriodoAcademicoCreado</c> hacia MS-AUD y réplicas.
/// </summary>
public sealed record class PeriodoAcademicoCreadoPayload
{
    public const string ProductorOficial = "ms-plt";
    public const string AccionAuditoriaEsperada = "REGISTRAR_AUDITORIA_PERIODO_CREADO";

    [JsonPropertyName("periodoAcademicoId")]
    public Guid PeriodoAcademicoId { get; init; }

    [JsonPropertyName("codigo")]
    public string Codigo { get; init; } = string.Empty;

    [JsonPropertyName("nombre")]
    public string Nombre { get; init; } = string.Empty;

    [JsonPropertyName("ordenSecuencia")]
    public int OrdenSecuencia { get; init; }

    [JsonPropertyName("fechaInicio")]
    public DateOnly FechaInicio { get; init; }

    [JsonPropertyName("fechaFin")]
    public DateOnly FechaFin { get; init; }

    [JsonPropertyName("estado")]
    public string Estado { get; init; } = string.Empty;

    [JsonPropertyName("esActual")]
    public bool EsActual { get; init; }

    [JsonPropertyName("actorId")]
    public Guid ActorId { get; init; }

    [JsonPropertyName("fechaUtc")]
    public DateTimeOffset FechaUtc { get; init; }

    public static EventoIntegracion<PeriodoAcademicoCreadoPayload> CrearSobreIntegracion(
        PeriodoAcademicoCreadoEvento evento)
    {
        ArgumentNullException.ThrowIfNull(evento);

        return new EventoIntegracion<PeriodoAcademicoCreadoPayload>
        {
            EventId = evento.EventId,
            OccurredAt = evento.FechaUtc,
            CorrelationId = evento.CorrelationId,
            Producer = ProductorOficial,
            AggregateId = evento.PeriodoAcademicoId,
            AggregateVersion = 1,
            AccionEsperada = AccionAuditoriaEsperada,
            Payload = new PeriodoAcademicoCreadoPayload
            {
                PeriodoAcademicoId = evento.PeriodoAcademicoId,
                Codigo = evento.Codigo,
                Nombre = evento.Nombre,
                OrdenSecuencia = evento.OrdenSecuencia,
                FechaInicio = evento.FechaInicio,
                FechaFin = evento.FechaFin,
                Estado = evento.Estado.ACodigo(),
                EsActual = evento.EsActual,
                ActorId = evento.UsuarioActorId,
                FechaUtc = evento.FechaUtc
            }
        };
    }
}

/// <summary>
/// Carga útil del evento de integración <c>PeriodoAcademicoActualizado</c> hacia MS-AUD y réplicas.
/// </summary>
public sealed record class PeriodoAcademicoActualizadoPayload
{
    public const string ProductorOficial = "ms-plt";
    public const string AccionAuditoriaEsperada = "REGISTRAR_AUDITORIA_PERIODO_ACTUALIZADO";

    [JsonPropertyName("periodoAcademicoId")]
    public Guid PeriodoAcademicoId { get; init; }

    [JsonPropertyName("estadoAntes")]
    public SnapshotPeriodoPayload EstadoAntes { get; init; } = new();

    [JsonPropertyName("estadoDespues")]
    public SnapshotPeriodoPayload EstadoDespues { get; init; } = new();

    [JsonPropertyName("motivo")]
    public string? Motivo { get; init; }

    [JsonPropertyName("actorId")]
    public Guid ActorId { get; init; }

    [JsonPropertyName("fechaUtc")]
    public DateTimeOffset FechaUtc { get; init; }

    [JsonPropertyName("version")]
    public int Version { get; init; }

    public static EventoIntegracion<PeriodoAcademicoActualizadoPayload> CrearSobreIntegracion(
        PeriodoAcademicoActualizadoEvento evento)
    {
        ArgumentNullException.ThrowIfNull(evento);

        return new EventoIntegracion<PeriodoAcademicoActualizadoPayload>
        {
            EventId = evento.EventId,
            OccurredAt = evento.FechaUtc,
            CorrelationId = evento.CorrelationId,
            Producer = ProductorOficial,
            AggregateId = evento.PeriodoAcademicoId,
            AggregateVersion = evento.Version,
            AccionEsperada = AccionAuditoriaEsperada,
            Payload = new PeriodoAcademicoActualizadoPayload
            {
                PeriodoAcademicoId = evento.PeriodoAcademicoId,
                EstadoAntes = SnapshotPeriodoPayload.DesdeDominio(evento.EstadoAntes),
                EstadoDespues = SnapshotPeriodoPayload.DesdeDominio(evento.EstadoDespues),
                Motivo = evento.Motivo,
                ActorId = evento.UsuarioActorId,
                FechaUtc = evento.FechaUtc,
                Version = evento.Version
            }
        };
    }
}

/// <summary>
/// Carga útil del evento de integración <c>PeriodoAcademicoActivado</c> hacia MS-PRG, MS-POS, MS-BEC y MS-AUD.
/// </summary>
public sealed record class PeriodoAcademicoActivadoPayload
{
    public const string ProductorOficial = "ms-plt";
    public const string AccionAuditoriaEsperada = "REGISTRAR_AUDITORIA_PERIODO_ACTIVADO";

    [JsonPropertyName("periodoEntranteId")]
    public Guid PeriodoEntranteId { get; init; }

    [JsonPropertyName("codigoEntrante")]
    public string CodigoEntrante { get; init; } = string.Empty;

    [JsonPropertyName("nombreEntrante")]
    public string NombreEntrante { get; init; } = string.Empty;

    [JsonPropertyName("ordenSecuenciaEntrante")]
    public int OrdenSecuenciaEntrante { get; init; }

    [JsonPropertyName("periodoSalienteId")]
    public Guid? PeriodoSalienteId { get; init; }

    [JsonPropertyName("codigoSaliente")]
    public string? CodigoSaliente { get; init; }

    [JsonPropertyName("actorId")]
    public Guid ActorId { get; init; }

    [JsonPropertyName("fechaUtc")]
    public DateTimeOffset FechaUtc { get; init; }

    [JsonPropertyName("versionEntrante")]
    public int VersionEntrante { get; init; }

    public static EventoIntegracion<PeriodoAcademicoActivadoPayload> CrearSobreIntegracion(
        PeriodoAcademicoActivadoEvento evento)
    {
        ArgumentNullException.ThrowIfNull(evento);

        return new EventoIntegracion<PeriodoAcademicoActivadoPayload>
        {
            EventId = evento.EventId,
            OccurredAt = evento.FechaUtc,
            CorrelationId = evento.CorrelationId,
            Producer = ProductorOficial,
            AggregateId = evento.PeriodoEntranteId,
            AggregateVersion = evento.VersionEntrante,
            AccionEsperada = AccionAuditoriaEsperada,
            Payload = new PeriodoAcademicoActivadoPayload
            {
                PeriodoEntranteId = evento.PeriodoEntranteId,
                CodigoEntrante = evento.CodigoEntrante,
                NombreEntrante = evento.NombreEntrante,
                OrdenSecuenciaEntrante = evento.OrdenSecuenciaEntrante,
                PeriodoSalienteId = evento.PeriodoSalienteId,
                CodigoSaliente = evento.CodigoSaliente,
                ActorId = evento.UsuarioActorId,
                FechaUtc = evento.FechaUtc,
                VersionEntrante = evento.VersionEntrante
            }
        };
    }
}
