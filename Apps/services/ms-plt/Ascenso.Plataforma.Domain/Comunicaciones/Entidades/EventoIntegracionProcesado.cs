using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Excepciones;

namespace Ascenso.Plataforma.Domain.Comunicaciones.Entidades;

/// <summary>
/// Registro append-only de idempotencia de negocio para eventos de integración consumidos por <c>MS-PLT</c>.
/// Garantiza deduplicación estricta por <c>eventId</c> (independiente del <c>MessageId</c> de transporte)
/// y correlación opcional por <c>(correlationId, becaId)</c> en consecuencias de ciclo de vida.
/// </summary>
public sealed class EventoIntegracionProcesado : EntidadInmutable
{
    public const int LongitudMaximaTipoEvento = 80;
    public const int LongitudMaximaClaveCorrelacion = 120;

    private EventoIntegracionProcesado()
    {
    }

    private EventoIntegracionProcesado(
        Guid eventId,
        string tipoEvento,
        Guid correlationId,
        Guid? becaId,
        string? claveDeduplicacionCorrelacion,
        DateTimeOffset fechaProcesamientoUtc,
        Guid usuarioAutorId)
        : base(eventId, fechaProcesamientoUtc, usuarioAutorId, correlationId)
    {
        TipoEvento = tipoEvento;
        BecaId = becaId;
        ClaveDeduplicacionCorrelacion = claveDeduplicacionCorrelacion;
    }

    public Guid EventId => Id;

    public string TipoEvento { get; private set; } = string.Empty;

    public Guid? BecaId { get; private set; }

    public string? ClaveDeduplicacionCorrelacion { get; private set; }

    public static string ConstruirClaveDeduplicacionCicloVidaBeca(Guid correlationId, Guid becaId)
    {
        if (correlationId == Guid.Empty)
        {
            throw new NotificacionComiteInvalidaException("El identificador de correlación es obligatorio.");
        }

        if (becaId == Guid.Empty)
        {
            throw new NotificacionComiteInvalidaException("El identificador de beca es obligatorio.");
        }

        return $"CONSECUENCIA_CICLO_VIDA:{correlationId:N}:{becaId:N}";
    }

    public static EventoIntegracionProcesado Crear(
        Guid eventId,
        string tipoEvento,
        Guid correlationId,
        Guid? becaId,
        string? claveDeduplicacionCorrelacion,
        DateTimeOffset fechaProcesamientoUtc,
        Guid? usuarioAutorId = null)
    {
        if (eventId == Guid.Empty)
        {
            throw new NotificacionComiteInvalidaException("El identificador del evento de integración es obligatorio.");
        }

        if (correlationId == Guid.Empty)
        {
            throw new NotificacionComiteInvalidaException("El identificador de correlación del evento es obligatorio.");
        }

        if (string.IsNullOrWhiteSpace(tipoEvento))
        {
            throw new NotificacionComiteInvalidaException("El tipo de evento de integración es obligatorio.");
        }

        var tipoEventoLimpio = tipoEvento.Trim();
        if (tipoEventoLimpio.Length > LongitudMaximaTipoEvento)
        {
            throw new NotificacionComiteInvalidaException(
                $"El tipo de evento no puede exceder {LongitudMaximaTipoEvento} caracteres.");
        }

        if (becaId.HasValue && becaId.Value == Guid.Empty)
        {
            throw new NotificacionComiteInvalidaException("El identificador de beca no puede ser vacío.");
        }

        string? claveLimpia = null;
        if (!string.IsNullOrWhiteSpace(claveDeduplicacionCorrelacion))
        {
            claveLimpia = claveDeduplicacionCorrelacion.Trim();
            if (claveLimpia.Length > LongitudMaximaClaveCorrelacion)
            {
                throw new NotificacionComiteInvalidaException(
                    $"La clave de deduplicación de correlación no puede exceder {LongitudMaximaClaveCorrelacion} caracteres.");
            }
        }

        if (fechaProcesamientoUtc == default)
        {
            throw new NotificacionComiteInvalidaException("La fecha de procesamiento del evento es obligatoria.");
        }

        return new EventoIntegracionProcesado(
            eventId,
            tipoEventoLimpio,
            correlationId,
            becaId,
            claveLimpia,
            fechaProcesamientoUtc,
            usuarioAutorId ?? UsuarioSistema.Id);
    }
}
