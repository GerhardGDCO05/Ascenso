using System.Text.Json.Serialization;
using Ascenso.Plataforma.Domain.SeguridadOtp.Enums;
using Ascenso.Plataforma.Domain.SeguridadOtp.Eventos;

namespace Ascenso.Plataforma.Application.IntegracionEventos;

/// <summary>
/// Carga útil del evento de seguridad <c>EventoSeguridadOTP</c> publicado en modo fire-and-forget
/// hacia mensajería compatible con auditoría (RN-PLT-03). Jamás expone el código OTP ni su hash.
/// </summary>
public sealed record class EventoSeguridadOtpPayload
{
    public const string ProductorOficial = "ms-plt";

    [JsonPropertyName("autorizacionOtpId")]
    public Guid AutorizacionOtpId { get; init; }

    [JsonPropertyName("usuarioId")]
    public Guid UsuarioId { get; init; }

    [JsonPropertyName("operacion")]
    public string Operacion { get; init; } = string.Empty;

    [JsonPropertyName("recursoTipo")]
    public string RecursoTipo { get; init; } = string.Empty;

    [JsonPropertyName("recursoId")]
    public Guid RecursoId { get; init; }

    [JsonPropertyName("motivoEvento")]
    public string MotivoEvento { get; init; } = string.Empty;

    [JsonPropertyName("intentosFallidos")]
    public int IntentosFallidos { get; init; }

    [JsonPropertyName("bloqueadoHastaUtc")]
    public DateTimeOffset? BloqueadoHastaUtc { get; init; }

    [JsonPropertyName("ipSolicitud")]
    public string? IpSolicitud { get; init; }

    public static EventoSeguridadOtpPayload DesdeDominio(EventoSeguridadOtpRegistrado evento)
    {
        ArgumentNullException.ThrowIfNull(evento);

        return new EventoSeguridadOtpPayload
        {
            AutorizacionOtpId = evento.AutorizacionOtpId,
            UsuarioId = evento.UsuarioId,
            Operacion = evento.Operacion.ACodigo(),
            RecursoTipo = evento.RecursoTipo,
            RecursoId = evento.RecursoId,
            MotivoEvento = evento.MotivoEvento,
            IntentosFallidos = evento.IntentosFallidos,
            BloqueadoHastaUtc = evento.BloqueadoHastaUtc,
            IpSolicitud = evento.IpSolicitud
        };
    }
}
