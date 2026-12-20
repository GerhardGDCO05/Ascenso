using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Comunicaciones.Agregados;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;
using Ascenso.Plataforma.Domain.Excepciones;

namespace Ascenso.Plataforma.Domain.Comunicaciones.Entidades;

/// <summary>
/// Registro append-only de idempotencia que garantiza que un mismo recordatorio preventivo
/// se envíe como máximo una vez por tipo de plazo, convocatoria, destinatario y día de anticipación (RN-PLT-06).
/// </summary>
public sealed class RegistroRecordatorio : EntidadInmutable
{
    private RegistroRecordatorio()
    {
    }

    private RegistroRecordatorio(
        Guid id,
        TipoPlazoVencimiento tipoPlazo,
        Guid referenciaId,
        Guid usuarioDestinatarioId,
        int diasAnticipacion,
        Guid notificacionId,
        Guid usuarioAutorId,
        Guid correlacionId,
        DateTimeOffset fechaCreacionUtc)
        : base(id, fechaCreacionUtc, usuarioAutorId, correlacionId)
    {
        TipoPlazo = tipoPlazo;
        ReferenciaId = referenciaId;
        UsuarioDestinatarioId = usuarioDestinatarioId;
        DiasAnticipacion = diasAnticipacion;
        NotificacionId = notificacionId;
    }

    public TipoPlazoVencimiento TipoPlazo { get; private set; }

    public Guid ReferenciaId { get; private set; }

    public Guid UsuarioDestinatarioId { get; private set; }

    public int DiasAnticipacion { get; private set; }

    public Guid NotificacionId { get; private set; }

    public static RegistroRecordatorio Crear(
        Guid id,
        TipoPlazoVencimiento tipoPlazo,
        Guid referenciaId,
        Guid usuarioDestinatarioId,
        int diasAnticipacion,
        Guid notificacionId,
        Guid usuarioAutorId,
        Guid correlacionId,
        DateTimeOffset fechaCreacionUtc)
    {
        if (referenciaId == Guid.Empty)
        {
            throw new NotificacionComiteInvalidaException("El identificador de referencia del recordatorio es obligatorio.");
        }

        if (usuarioDestinatarioId == Guid.Empty)
        {
            throw new NotificacionComiteInvalidaException("El identificador del destinatario del recordatorio es obligatorio.");
        }

        if (notificacionId == Guid.Empty)
        {
            throw new NotificacionComiteInvalidaException("El identificador de la notificación asociada es obligatorio.");
        }

        if (diasAnticipacion is < ConfiguracionRecordatorio.DiasMinimo or > ConfiguracionRecordatorio.DiasMaximo)
        {
            throw new DiasAnticipacionInvalidosException(
                $"Los días de anticipación del recordatorio deben estar entre {ConfiguracionRecordatorio.DiasMinimo} y {ConfiguracionRecordatorio.DiasMaximo}.");
        }

        return new RegistroRecordatorio(
            id,
            tipoPlazo,
            referenciaId,
            usuarioDestinatarioId,
            diasAnticipacion,
            notificacionId,
            usuarioAutorId,
            correlacionId,
            fechaCreacionUtc);
    }
}
