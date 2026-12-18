using System.Text.Json.Serialization;
using Ascenso.Plataforma.Application.Mensajeria.Servicios;
using Ascenso.Plataforma.Domain.Mensajeria.Eventos;

namespace Ascenso.Plataforma.Application.IntegracionEventos;

/// <summary>
/// Carga útil del evento <c>ConsultaCreada</c> publicada sin datos socioeconómicos ni PII sensible (RF-32).
/// </summary>
public sealed record class ConsultaCreadaPayload
{
    public const string ProductorOficial = "ms-plt";
    public const string AccionEsperadaAvisoEquipo = "NOTIFICAR_EQUIPO_NUEVA_CONSULTA";

    [JsonPropertyName("consultaId")]
    public Guid ConsultaId { get; init; }

    [JsonPropertyName("usuarioSolicitanteId")]
    public Guid UsuarioSolicitanteId { get; init; }

    [JsonPropertyName("tipoReferencia")]
    public string TipoReferencia { get; init; } = string.Empty;

    [JsonPropertyName("referenciaId")]
    public Guid ReferenciaId { get; init; }

    [JsonPropertyName("programaId")]
    public Guid ProgramaId { get; init; }

    [JsonPropertyName("mensajeInicialId")]
    public Guid MensajeInicialId { get; init; }

    [JsonPropertyName("equipoConectadoEnHilo")]
    public bool EquipoConectadoEnHilo { get; init; }

    [JsonPropertyName("fechaCreacionUtc")]
    public DateTimeOffset FechaCreacionUtc { get; init; }

    public static EventoIntegracion<ConsultaCreadaPayload> CrearSobreIntegracion(ConsultaCreadaEvento evento)
    {
        ArgumentNullException.ThrowIfNull(evento);

        return new EventoIntegracion<ConsultaCreadaPayload>
        {
            EventId = evento.EventId,
            OccurredAt = evento.OccurredAt,
            CorrelationId = evento.CorrelationId,
            Producer = ProductorOficial,
            AggregateId = evento.ConsultaId,
            AggregateVersion = evento.VersionConsulta,
            AccionEsperada = AccionEsperadaAvisoEquipo,
            Payload = new ConsultaCreadaPayload
            {
                ConsultaId = evento.ConsultaId,
                UsuarioSolicitanteId = evento.UsuarioSolicitanteId,
                TipoReferencia = ConsultaMapeador.FormatearTipoReferencia(evento.TipoReferencia),
                ReferenciaId = evento.ReferenciaId,
                ProgramaId = evento.ProgramaId,
                MensajeInicialId = evento.MensajeInicialId,
                EquipoConectadoEnHilo = evento.EquipoConectadoEnHilo,
                FechaCreacionUtc = evento.OccurredAt
            }
        };
    }
}

/// <summary>
/// Carga útil del evento <c>MensajeConsultaEnviado</c> publicada sin datos socioeconómicos ni PII sensible (RF-32).
/// </summary>
public sealed record class MensajeConsultaEnviadoPayload
{
    public const string AccionEsperadaAvisoMensaje = "NOTIFICAR_EQUIPO_MENSAJE_CONSULTA";

    [JsonPropertyName("consultaId")]
    public Guid ConsultaId { get; init; }

    [JsonPropertyName("mensajeId")]
    public Guid MensajeId { get; init; }

    [JsonPropertyName("usuarioRemitenteId")]
    public Guid UsuarioRemitenteId { get; init; }

    [JsonPropertyName("rolRemitente")]
    public string RolRemitente { get; init; } = string.Empty;

    [JsonPropertyName("tipoReferencia")]
    public string TipoReferencia { get; init; } = string.Empty;

    [JsonPropertyName("referenciaId")]
    public Guid ReferenciaId { get; init; }

    [JsonPropertyName("programaId")]
    public Guid ProgramaId { get; init; }

    [JsonPropertyName("estadoAnterior")]
    public string EstadoAnterior { get; init; } = string.Empty;

    [JsonPropertyName("estadoActual")]
    public string EstadoActual { get; init; } = string.Empty;

    [JsonPropertyName("equipoConectadoEnHilo")]
    public bool EquipoConectadoEnHilo { get; init; }

    [JsonPropertyName("fechaEnvioUtc")]
    public DateTimeOffset FechaEnvioUtc { get; init; }

    public static EventoIntegracion<MensajeConsultaEnviadoPayload> CrearSobreIntegracion(
        MensajeConsultaEnviadoEvento evento)
    {
        ArgumentNullException.ThrowIfNull(evento);

        return new EventoIntegracion<MensajeConsultaEnviadoPayload>
        {
            EventId = evento.EventId,
            OccurredAt = evento.OccurredAt,
            CorrelationId = evento.CorrelationId,
            Producer = ConsultaCreadaPayload.ProductorOficial,
            AggregateId = evento.ConsultaId,
            AggregateVersion = evento.VersionConsulta,
            AccionEsperada = AccionEsperadaAvisoMensaje,
            Payload = new MensajeConsultaEnviadoPayload
            {
                ConsultaId = evento.ConsultaId,
                MensajeId = evento.MensajeId,
                UsuarioRemitenteId = evento.UsuarioRemitenteId,
                RolRemitente = evento.RolRemitente,
                TipoReferencia = ConsultaMapeador.FormatearTipoReferencia(evento.TipoReferencia),
                ReferenciaId = evento.ReferenciaId,
                ProgramaId = evento.ProgramaId,
                EstadoAnterior = ConsultaMapeador.FormatearEstado(evento.EstadoAnterior),
                EstadoActual = ConsultaMapeador.FormatearEstado(evento.EstadoActual),
                EquipoConectadoEnHilo = evento.EquipoConectadoEnHilo,
                FechaEnvioUtc = evento.OccurredAt
            }
        };
    }
}

/// <summary>
/// Carga útil del evento <c>ConsultaCerrada</c> publicada sin PII ni el texto de la nota interna (RF-32).
/// </summary>
public sealed record class ConsultaCerradaPayload
{
    public const string AccionEsperadaAuditoriaCierre = "REGISTRAR_CIERRE_CONSULTA";

    [JsonPropertyName("consultaId")]
    public Guid ConsultaId { get; init; }

    [JsonPropertyName("usuarioSolicitanteId")]
    public Guid UsuarioSolicitanteId { get; init; }

    [JsonPropertyName("usuarioCierreId")]
    public Guid UsuarioCierreId { get; init; }

    [JsonPropertyName("tipoReferencia")]
    public string TipoReferencia { get; init; } = string.Empty;

    [JsonPropertyName("referenciaId")]
    public Guid ReferenciaId { get; init; }

    [JsonPropertyName("programaId")]
    public Guid ProgramaId { get; init; }

    [JsonPropertyName("estadoAnterior")]
    public string EstadoAnterior { get; init; } = string.Empty;

    [JsonPropertyName("estadoActual")]
    public string EstadoActual { get; init; } = ConsultaMapeador.EstadoCerrada;

    [JsonPropertyName("tieneNotaInterna")]
    public bool TieneNotaInterna { get; init; }

    [JsonPropertyName("fechaCierreUtc")]
    public DateTimeOffset FechaCierreUtc { get; init; }

    public static EventoIntegracion<ConsultaCerradaPayload> CrearSobreIntegracion(ConsultaCerradaEvento evento)
    {
        ArgumentNullException.ThrowIfNull(evento);

        return new EventoIntegracion<ConsultaCerradaPayload>
        {
            EventId = evento.EventId,
            OccurredAt = evento.OccurredAt,
            CorrelationId = evento.CorrelationId,
            Producer = ConsultaCreadaPayload.ProductorOficial,
            AggregateId = evento.ConsultaId,
            AggregateVersion = evento.VersionConsulta,
            AccionEsperada = AccionEsperadaAuditoriaCierre,
            Payload = new ConsultaCerradaPayload
            {
                ConsultaId = evento.ConsultaId,
                UsuarioSolicitanteId = evento.UsuarioSolicitanteId,
                UsuarioCierreId = evento.UsuarioCierreId,
                TipoReferencia = ConsultaMapeador.FormatearTipoReferencia(evento.TipoReferencia),
                ReferenciaId = evento.ReferenciaId,
                ProgramaId = evento.ProgramaId,
                EstadoAnterior = ConsultaMapeador.FormatearEstado(evento.EstadoAnterior),
                EstadoActual = ConsultaMapeador.EstadoCerrada,
                TieneNotaInterna = evento.TieneNotaInterna,
                FechaCierreUtc = evento.FechaCierreUtc
            }
        };
    }
}
