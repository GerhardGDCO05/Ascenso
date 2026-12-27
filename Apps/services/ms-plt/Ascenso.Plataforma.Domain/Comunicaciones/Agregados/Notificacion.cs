using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;
using Ascenso.Plataforma.Domain.Excepciones;

namespace Ascenso.Plataforma.Domain.Comunicaciones.Agregados;

/// <summary>
/// Agregado raíz que representa una notificación enviada a un usuario en su bandeja interna
/// junto con el estado de entrega de su copia por correo electrónico (RF-31).
/// </summary>
public sealed class Notificacion : AggregateRoot
{
    public const int LongitudMaximaTitulo = 200;
    public const int LongitudMaximaMensaje = 2000;
    public const int LongitudMaximaAccionEsperada = 200;
    public const int LongitudMaximaUrlAccion = 500;
    public const int LongitudMaximaEntidadTipo = 40;
    public const int LongitudMaximaDetalleError = 500;
    public const string EntidadTipoConvocatoria = "CONVOCATORIA";
    public const string EntidadTipoBeca = "BECA";
    public const string EntidadTipoReporteAcademico = "REPORTE_ACADEMICO";
    public const string EntidadTipoEvaluacionPermanencia = "EVALUACION_PERMANENCIA";
    public const string EntidadTipoPostulacion = "POSTULACION";
    public const string EntidadTipoDocumentoPostulacion = "DOCUMENTO_POSTULACION";
    public const string EntidadTipoOfertaBeca = "OFERTA_BECA";
    public const string EntidadTipoDesembolso = "DESEMBOLSO";
    public const string EntidadTipoCompromisoBecario = "COMPROMISO_BECARIO";
    public const string DetalleDestinatarioSinCorreo = "DESTINATARIO_SIN_CORREO";

    private Notificacion()
    {
    }

    private Notificacion(
        Guid id,
        Guid usuarioDestinatarioId,
        TipoHitoNotificacion tipoHito,
        CanalNotificacion canal,
        PrioridadNotificacion prioridad,
        string titulo,
        string mensaje,
        string? accionEsperada,
        string? urlAccion,
        string entidadTipo,
        Guid entidadId,
        Guid actorId,
        DateTimeOffset ahoraUtc)
        : base(id, ahoraUtc, actorId)
    {
        UsuarioDestinatarioId = usuarioDestinatarioId;
        TipoHito = tipoHito;
        Canal = canal;
        Prioridad = prioridad;
        EstadoEnvio = EstadoEnvioNotificacion.Pendiente;
        IntentosEnvio = 0;
        Titulo = titulo;
        Mensaje = mensaje;
        AccionEsperada = accionEsperada;
        UrlAccion = urlAccion;
        EntidadTipo = entidadTipo;
        EntidadId = entidadId;
        Leida = false;
    }

    public Guid UsuarioDestinatarioId { get; private set; }

    public TipoHitoNotificacion TipoHito { get; private set; }

    public CanalNotificacion Canal { get; private set; }

    public PrioridadNotificacion Prioridad { get; private set; }

    public EstadoEnvioNotificacion EstadoEnvio { get; private set; }

    public int IntentosEnvio { get; private set; }

    public string? DetalleErrorEnvio { get; private set; }

    public string Titulo { get; private set; } = string.Empty;

    public string Mensaje { get; private set; } = string.Empty;

    public string? AccionEsperada { get; private set; }

    public string? UrlAccion { get; private set; }

    public string EntidadTipo { get; private set; } = string.Empty;

    public Guid EntidadId { get; private set; }

    public bool Leida { get; private set; }

    public DateTimeOffset? FechaEnvio { get; private set; }

    public DateTimeOffset? FechaLectura { get; private set; }

    public static Notificacion CrearParaComite(
        Guid id,
        Guid usuarioDestinatarioId,
        TipoHitoNotificacion tipoHito,
        PrioridadNotificacion prioridad,
        string titulo,
        string mensaje,
        string? accionEsperada,
        string? urlAccion,
        string entidadTipo,
        Guid entidadId,
        Guid actorId,
        DateTimeOffset ahoraUtc)
    {
        if (usuarioDestinatarioId == Guid.Empty)
        {
            throw new NotificacionComiteInvalidaException("El identificador del evaluador destinatario es obligatorio.");
        }

        if (entidadId == Guid.Empty)
        {
            throw new NotificacionComiteInvalidaException("El identificador de la entidad referenciada es obligatorio.");
        }

        var tituloLimpio = ValidarTextoObligatorio(titulo, "título", LongitudMaximaTitulo);
        var mensajeLimpio = ValidarTextoObligatorio(mensaje, "mensaje", LongitudMaximaMensaje);
        var entidadTipoLimpia = ValidarTextoObligatorio(entidadTipo, "tipo de entidad", LongitudMaximaEntidadTipo);
        var accionLimpia = ValidarTextoOpcional(accionEsperada, "acción esperada", LongitudMaximaAccionEsperada);
        var urlLimpia = ValidarTextoOpcional(urlAccion, "URL de acción", LongitudMaximaUrlAccion);

        return new Notificacion(
            id,
            usuarioDestinatarioId,
            tipoHito,
            CanalNotificacion.CorreoEInterna,
            prioridad,
            tituloLimpio,
            mensajeLimpio,
            accionLimpia,
            urlLimpia,
            entidadTipoLimpia,
            entidadId,
            actorId,
            ahoraUtc);
    }

    public static Notificacion CrearParaSeguimientoAcademico(
        Guid id,
        Guid usuarioDestinatarioId,
        TipoHitoNotificacion tipoHito,
        PrioridadNotificacion prioridad,
        string titulo,
        string mensaje,
        string? accionEsperada,
        string? urlAccion,
        string entidadTipo,
        Guid entidadId,
        Guid actorId,
        DateTimeOffset ahoraUtc)
    {
        if (tipoHito is not (TipoHitoNotificacion.ReporteAcademicoEntregado
            or TipoHitoNotificacion.AlertaReporteAcademicoTardio
            or TipoHitoNotificacion.EvaluacionPermanenciaIncumplimiento
            or TipoHitoNotificacion.ConsecuenciaPermanenciaAplicada))
        {
            throw new NotificacionComiteInvalidaException(
                "El tipo de hito no corresponde a seguimiento académico de becas.");
        }

        if (usuarioDestinatarioId == Guid.Empty)
        {
            throw new NotificacionComiteInvalidaException("El identificador del usuario destinatario es obligatorio.");
        }

        if (entidadId == Guid.Empty)
        {
            throw new NotificacionComiteInvalidaException("El identificador de la entidad referenciada es obligatorio.");
        }

        var tituloLimpio = ValidarTextoObligatorio(titulo, "título", LongitudMaximaTitulo);
        var mensajeLimpio = ValidarTextoObligatorio(mensaje, "mensaje", LongitudMaximaMensaje);
        var entidadTipoLimpia = ValidarTextoObligatorio(entidadTipo, "tipo de entidad", LongitudMaximaEntidadTipo);
        var accionLimpia = ValidarTextoOpcional(accionEsperada, "acción esperada", LongitudMaximaAccionEsperada);
        var urlLimpia = ValidarTextoOpcional(urlAccion, "URL de acción", LongitudMaximaUrlAccion);

        return new Notificacion(
            id,
            usuarioDestinatarioId,
            tipoHito,
            CanalNotificacion.CorreoEInterna,
            prioridad,
            tituloLimpio,
            mensajeLimpio,
            accionLimpia,
            urlLimpia,
            entidadTipoLimpia,
            entidadId,
            actorId,
            ahoraUtc);
    }

    /// <summary>
    /// Crea la notificación de un hito del ciclo de vida del postulante o becario (RF-29 / HU-29A)
    /// o de un recordatorio de sus plazos (RF-30 / HU-30A). Siempre se entrega por bandeja y correo.
    /// </summary>
    public static Notificacion CrearParaPostulante(
        Guid id,
        Guid usuarioDestinatarioId,
        TipoHitoNotificacion tipoHito,
        PrioridadNotificacion prioridad,
        string titulo,
        string mensaje,
        string accionEsperada,
        string? urlAccion,
        string entidadTipo,
        Guid entidadId,
        Guid actorId,
        DateTimeOffset ahoraUtc)
    {
        if (!EsHitoDePostulante(tipoHito))
        {
            throw new NotificacionComiteInvalidaException(
                "El tipo de hito no corresponde al ciclo de vida del postulante o becario.");
        }

        if (usuarioDestinatarioId == Guid.Empty)
        {
            throw new NotificacionComiteInvalidaException("El identificador del usuario destinatario es obligatorio.");
        }

        if (entidadId == Guid.Empty)
        {
            throw new NotificacionComiteInvalidaException("El identificador de la entidad referenciada es obligatorio.");
        }

        var tituloLimpio = ValidarTextoObligatorio(titulo, "título", LongitudMaximaTitulo);
        var mensajeLimpio = ValidarTextoObligatorio(mensaje, "mensaje", LongitudMaximaMensaje);
        var entidadTipoLimpia = ValidarTextoObligatorio(entidadTipo, "tipo de entidad", LongitudMaximaEntidadTipo);
        var accionLimpia = ValidarTextoObligatorio(accionEsperada, "acción esperada", LongitudMaximaAccionEsperada);
        var urlLimpia = ValidarTextoOpcional(urlAccion, "URL de acción", LongitudMaximaUrlAccion);

        return new Notificacion(
            id,
            usuarioDestinatarioId,
            tipoHito,
            CanalNotificacion.CorreoEInterna,
            prioridad,
            tituloLimpio,
            mensajeLimpio,
            accionLimpia,
            urlLimpia,
            entidadTipoLimpia,
            entidadId,
            actorId,
            ahoraUtc);
    }

    /// <summary>Indica si el hito pertenece al ciclo de vida del postulante o becario (RF-29 / RF-30).</summary>
    public static bool EsHitoDePostulante(TipoHitoNotificacion tipoHito) =>
        tipoHito is >= TipoHitoNotificacion.PostulacionRecibida
            and <= TipoHitoNotificacion.RecordatorioPlazoBecario;

    public static PrioridadNotificacion CalcularPrioridadRecordatorio(int diasRestantes) =>
        diasRestantes <= 2
            ? PrioridadNotificacion.Alta
            : PrioridadNotificacion.Normal;

    public void MarcarEnviada(DateTimeOffset ahoraUtc, Guid? actorId = null)
    {
        EstadoEnvio = EstadoEnvioNotificacion.Enviada;
        IntentosEnvio++;
        DetalleErrorEnvio = null;
        FechaEnvio = ahoraUtc.ToUniversalTime();
        ActualizarAuditoria(actorId ?? UsuarioSistema.Id, ahoraUtc);
    }

    public void MarcarFallidaPorDestinatarioSinCorreo(DateTimeOffset ahoraUtc, Guid? actorId = null) =>
        MarcarFallida(DetalleDestinatarioSinCorreo, ahoraUtc, actorId);

    public void MarcarFallida(string detalleError, DateTimeOffset ahoraUtc, Guid? actorId = null)
    {
        var detalleLimpio = string.IsNullOrWhiteSpace(detalleError)
            ? "ERROR_ENVIO_CORREO"
            : detalleError.Trim();

        if (detalleLimpio.Length > LongitudMaximaDetalleError)
        {
            detalleLimpio = detalleLimpio[..LongitudMaximaDetalleError];
        }

        EstadoEnvio = EstadoEnvioNotificacion.Fallida;
        IntentosEnvio++;
        DetalleErrorEnvio = detalleLimpio;
        ActualizarAuditoria(actorId ?? UsuarioSistema.Id, ahoraUtc);
    }

    public void MarcarLeida(Guid usuarioSolicitanteId, DateTimeOffset ahoraUtc)
    {
        if (usuarioSolicitanteId == Guid.Empty || usuarioSolicitanteId != UsuarioDestinatarioId)
        {
            throw new NotificacionNoEncontradaException(Id);
        }

        if (Leida)
        {
            return;
        }

        Leida = true;
        FechaLectura = ahoraUtc.ToUniversalTime();
        ActualizarAuditoria(usuarioSolicitanteId, ahoraUtc);
    }

    private static string ValidarTextoObligatorio(string? valor, string nombreCampo, int longitudMaxima)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            throw new NotificacionComiteInvalidaException($"El campo '{nombreCampo}' de la notificación es obligatorio.");
        }

        var limpio = valor.Trim();
        if (limpio.Length > longitudMaxima)
        {
            throw new NotificacionComiteInvalidaException(
                $"El campo '{nombreCampo}' no puede exceder {longitudMaxima} caracteres.");
        }

        return limpio;
    }

    private static string? ValidarTextoOpcional(string? valor, string nombreCampo, int longitudMaxima)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            return null;
        }

        var limpio = valor.Trim();
        if (limpio.Length > longitudMaxima)
        {
            throw new NotificacionComiteInvalidaException(
                $"El campo '{nombreCampo}' no puede exceder {longitudMaxima} caracteres.");
        }

        return limpio;
    }
}
