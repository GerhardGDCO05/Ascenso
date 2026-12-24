using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.SeguridadOtp.Enums;

namespace Ascenso.Plataforma.Domain.SeguridadOtp.Eventos;

/// <summary>
/// Evento de dominio de seguridad OTP emitido al bloquear una autorización por intentos fallidos
/// o al detectarse un intento bajo bloqueo vigente (RN-PLT-03). Nunca incluye el código OTP ni su hash.
/// </summary>
public sealed record class EventoSeguridadOtpRegistrado : EventoDominio
{
    public const string MotivoBloqueadoIntentosFallidos = "OTP_BLOQUEADO_INTENTOS_FALLIDOS";
    public const string MotivoIntentoBajoBloqueoVigente = "OTP_INTENTO_BAJO_BLOQUEO_VIGENTE";

    public EventoSeguridadOtpRegistrado(
        Guid autorizacionOtpId,
        Guid usuarioId,
        TipoOperacionOtp operacion,
        string recursoTipo,
        Guid recursoId,
        string motivoEvento,
        int intentosFallidos,
        DateTimeOffset? bloqueadoHastaUtc,
        string? ipSolicitud,
        int versionAgregado,
        Guid correlacionId,
        DateTimeOffset ocurridoEnUtc,
        Guid? eventoId = null)
        : base(correlacionId, ocurridoEnUtc, eventoId)
    {
        if (autorizacionOtpId == Guid.Empty)
        {
            throw new ArgumentException("El identificador de la autorización OTP es obligatorio.", nameof(autorizacionOtpId));
        }

        if (usuarioId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del usuario es obligatorio.", nameof(usuarioId));
        }

        if (recursoId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del recurso es obligatorio.", nameof(recursoId));
        }

        if (string.IsNullOrWhiteSpace(recursoTipo))
        {
            throw new ArgumentException("El tipo de recurso es obligatorio.", nameof(recursoTipo));
        }

        if (string.IsNullOrWhiteSpace(motivoEvento))
        {
            throw new ArgumentException("El motivo del evento de seguridad es obligatorio.", nameof(motivoEvento));
        }

        if (intentosFallidos < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(intentosFallidos), "Los intentos fallidos no pueden ser negativos.");
        }

        if (versionAgregado < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(versionAgregado), "La versión del agregado debe ser positiva.");
        }

        _ = operacion.ACodigo();

        AutorizacionOtpId = autorizacionOtpId;
        UsuarioId = usuarioId;
        Operacion = operacion;
        RecursoTipo = recursoTipo.Trim().ToUpperInvariant();
        RecursoId = recursoId;
        MotivoEvento = motivoEvento.Trim().ToUpperInvariant();
        IntentosFallidos = intentosFallidos;
        BloqueadoHastaUtc = bloqueadoHastaUtc?.ToUniversalTime();
        IpSolicitud = string.IsNullOrWhiteSpace(ipSolicitud) ? null : ipSolicitud.Trim();
        VersionAgregado = versionAgregado;
    }

    public Guid AutorizacionOtpId { get; }

    public Guid UsuarioId { get; }

    public TipoOperacionOtp Operacion { get; }

    public string RecursoTipo { get; }

    public Guid RecursoId { get; }

    public string MotivoEvento { get; }

    public int IntentosFallidos { get; }

    public DateTimeOffset? BloqueadoHastaUtc { get; }

    public string? IpSolicitud { get; }

    public int VersionAgregado { get; }
}
