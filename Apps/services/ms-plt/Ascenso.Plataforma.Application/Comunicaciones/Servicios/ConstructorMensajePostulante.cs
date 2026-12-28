using System.Globalization;
using Ascenso.Plataforma.Domain.Comunicaciones.Agregados;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;

namespace Ascenso.Plataforma.Application.Comunicaciones.Servicios;

/// <summary>
/// Contenido de una notificación al postulante o becario: qué ocurrió y qué acción se espera (HU-29A).
/// </summary>
public sealed record MensajeHitoPostulante(
    TipoHitoNotificacion TipoHito,
    PrioridadNotificacion Prioridad,
    string Titulo,
    string Mensaje,
    string AccionEsperada,
    string? UrlAccion,
    string EntidadTipo,
    Guid EntidadId);

/// <summary>
/// Construye los textos de las notificaciones de hitos (RF-29) y de los recordatorios de plazos (RF-30)
/// del postulante y del becario. Los textos no incluyen montos, datos bancarios ni datos familiares.
/// </summary>
public static class ConstructorMensajePostulante
{
    public const string UrlMisPostulaciones = "/mis-postulaciones";
    public const string UrlMisOfertas = "/mis-ofertas";
    public const string UrlMisBecas = "/mis-becas";
    public const string UrlMiPerfil = "/mi-perfil";

    private static readonly TimeSpan _desfaseCaracas = TimeSpan.FromHours(-4);
    private static readonly CultureInfo _cultura = CultureInfo.GetCultureInfo("es-VE");

    public static DateOnly AFechaCaracas(DateTimeOffset instante) =>
        DateOnly.FromDateTime(instante.ToOffset(_desfaseCaracas).DateTime);

    public static string FormatearFecha(DateOnly fecha) =>
        fecha.ToString("dd/MM/yyyy", _cultura);

    public static string UrlPostulacion(Guid postulacionId) =>
        $"{UrlMisPostulaciones}/{postulacionId:D}";

    public static MensajeHitoPostulante PostulacionRecibida(Guid postulacionId, string codigo) =>
        new(
            TipoHitoNotificacion.PostulacionRecibida,
            PrioridadNotificacion.Normal,
            "Recibimos tu postulación",
            $"Tu postulación {Codigo(codigo)} fue recibida correctamente y pasó a verificación de requisitos.",
            "Mantente atento a tu bandeja: te avisaremos si falta algún documento y cuando haya un resultado.",
            UrlPostulacion(postulacionId),
            Notificacion.EntidadTipoPostulacion,
            postulacionId);

    public static MensajeHitoPostulante DocumentoRechazado(
        Guid postulacionId,
        Guid documentoId,
        string codigo,
        string motivo,
        DateOnly fechaLimite) =>
        new(
            TipoHitoNotificacion.DocumentoPostulacionRechazado,
            PrioridadNotificacion.Alta,
            "Falta corregir un documento de tu postulación",
            $"Un documento de tu postulación {Codigo(codigo)} fue observado. Motivo: {Recortar(motivo, 600)}",
            $"Carga el documento corregido antes del {FormatearFecha(fechaLimite)}. Si no lo haces, la postulación puede quedar no elegible.",
            UrlPostulacion(postulacionId),
            Notificacion.EntidadTipoDocumentoPostulacion,
            documentoId);

    public static MensajeHitoPostulante SubsanacionReabierta(
        Guid postulacionId,
        string codigo,
        int cantidadDocumentos,
        DateOnly fechaLimite) =>
        new(
            TipoHitoNotificacion.SubsanacionDocumentalReabierta,
            PrioridadNotificacion.Alta,
            "Se reabrió la corrección de documentos",
            $"La coordinación reabrió la corrección de {cantidadDocumentos} documento(s) de tu postulación {Codigo(codigo)}.",
            $"Carga los documentos corregidos antes del {FormatearFecha(fechaLimite)}.",
            UrlPostulacion(postulacionId),
            Notificacion.EntidadTipoPostulacion,
            postulacionId);

    public static MensajeHitoPostulante ResultadoElegibilidad(
        Guid postulacionId,
        string codigo,
        bool elegible,
        string? resumen) =>
        elegible
            ? new(
                TipoHitoNotificacion.PostulacionElegible,
                PrioridadNotificacion.Normal,
                "Tu postulación cumple los requisitos",
                $"Tu postulación {Codigo(codigo)} cumple los requisitos de elegibilidad y pasó a evaluación del comité.",
                "No necesitas hacer nada por ahora. Te avisaremos cuando el comité tenga un resultado.",
                UrlPostulacion(postulacionId),
                Notificacion.EntidadTipoPostulacion,
                postulacionId)
            : new(
                TipoHitoNotificacion.PostulacionNoElegible,
                PrioridadNotificacion.Alta,
                "Tu postulación no cumple los requisitos",
                string.IsNullOrWhiteSpace(resumen)
                    ? $"Tu postulación {Codigo(codigo)} fue dictaminada como no elegible."
                    : $"Tu postulación {Codigo(codigo)} fue dictaminada como no elegible. {Recortar(resumen, 800)}",
                "Revisa el detalle del dictamen. Si tienes dudas, escribe a la coordinación desde el canal de consultas.",
                UrlPostulacion(postulacionId),
                Notificacion.EntidadTipoPostulacion,
                postulacionId);

    public static MensajeHitoPostulante OfertaEmitida(Guid ofertaId, DateOnly fechaLimite) =>
        new(
            TipoHitoNotificacion.OfertaBecaEmitida,
            PrioridadNotificacion.Alta,
            "¡Tienes una oferta de beca!",
            "El comité seleccionó tu postulación y se emitió una oferta de beca a tu nombre.",
            $"Revisa la oferta y acéptala o recházala antes del {FormatearFecha(fechaLimite)}. Si no respondes, la oferta vence.",
            UrlMisOfertas,
            Notificacion.EntidadTipoOfertaBeca,
            ofertaId);

    public static MensajeHitoPostulante BecaActivada(Guid becaId) =>
        new(
            TipoHitoNotificacion.BecaActivada,
            PrioridadNotificacion.Normal,
            "Tu beca está activa",
            "Tu beca quedó activa para el periodo académico. Ya puedes consultar tu calendario de desembolsos.",
            "Revisa tus compromisos y las fechas de entrega de tu reporte académico.",
            UrlMisBecas,
            Notificacion.EntidadTipoBeca,
            becaId);

    public static MensajeHitoPostulante BecaReactivada(Guid becaId) =>
        new(
            TipoHitoNotificacion.BecaReactivada,
            PrioridadNotificacion.Normal,
            "Tu beca fue reactivada",
            "Tu beca volvió a estar activa y sus desembolsos se reanudan según el calendario.",
            "Revisa las próximas fechas de desembolso y de entrega de reporte académico.",
            UrlMisBecas,
            Notificacion.EntidadTipoBeca,
            becaId);

    public static MensajeHitoPostulante BecaSuspendida(Guid becaId) =>
        new(
            TipoHitoNotificacion.BecaSuspendida,
            PrioridadNotificacion.Alta,
            "Tu beca fue suspendida",
            "Tu beca pasó a estado suspendido. Mientras dure la suspensión no se programan desembolsos.",
            "Revisa el motivo en Mis becas y atiende lo que indique la coordinación para poder reactivarla.",
            UrlMisBecas,
            Notificacion.EntidadTipoBeca,
            becaId);

    public static MensajeHitoPostulante BecaRenovada(Guid becaId) =>
        new(
            TipoHitoNotificacion.BecaRenovada,
            PrioridadNotificacion.Normal,
            "Tu beca fue renovada",
            "Tu solicitud de renovación fue aprobada y tu beca continúa en el nuevo periodo académico.",
            "Revisa el detalle del nuevo periodo y tus compromisos en Mis becas.",
            UrlMisBecas,
            Notificacion.EntidadTipoBeca,
            becaId);

    public static MensajeHitoPostulante BecaFinalizada(Guid becaId, bool revocada) =>
        revocada
            ? new(
                TipoHitoNotificacion.BecaFinalizada,
                PrioridadNotificacion.Alta,
                "Tu beca fue revocada",
                "Tu beca fue revocada de forma definitiva y no se programarán más desembolsos.",
                "Revisa el detalle en Mis becas. Si tienes dudas, contacta a la coordinación del programa.",
                UrlMisBecas,
                Notificacion.EntidadTipoBeca,
                becaId)
            : new(
                TipoHitoNotificacion.BecaFinalizada,
                PrioridadNotificacion.Normal,
                "Tu beca concluyó",
                "Tu beca llegó a su cierre y no se programarán más desembolsos.",
                "Consulta tu historial en Mis becas.",
                UrlMisBecas,
                Notificacion.EntidadTipoBeca,
                becaId);

    public static MensajeHitoPostulante CompromisoRechazado(Guid compromisoId) =>
        new(
            TipoHitoNotificacion.CompromisoBecarioRechazado,
            PrioridadNotificacion.Alta,
            "Tu compromiso de becario fue rechazado",
            "La coordinación revisó tu compromiso de becario firmado y lo rechazó.",
            "Carga nuevamente el compromiso firmado y corregido desde Mis becas.",
            UrlMisBecas,
            Notificacion.EntidadTipoCompromisoBecario,
            compromisoId);

    public static MensajeHitoPostulante Desembolso(Guid desembolsoId, bool exitoso) =>
        exitoso
            ? new(
                TipoHitoNotificacion.DesembolsoConfirmado,
                PrioridadNotificacion.Normal,
                "Se confirmó un desembolso de tu beca",
                "Se confirmó un desembolso de tu beca. El monto se acredita en la cuenta registrada.",
                "Verifica la acreditación en tu cuenta. Si no la ves en los próximos días, contacta a la coordinación.",
                UrlMisBecas,
                Notificacion.EntidadTipoDesembolso,
                desembolsoId)
            : new(
                TipoHitoNotificacion.DesembolsoFallido,
                PrioridadNotificacion.Alta,
                "No se pudo completar un desembolso de tu beca",
                "Un desembolso de tu beca no pudo completarse.",
                "Verifica tus datos de pago en tu perfil. La coordinación reprogramará el desembolso.",
                UrlMiPerfil,
                Notificacion.EntidadTipoDesembolso,
                desembolsoId);

    /// <summary>Recordatorio preventivo de un plazo del postulante o becario (RF-30 / HU-30A).</summary>
    public static MensajeHitoPostulante Recordatorio(
        TipoPlazoVencimiento tipoPlazo,
        Guid referenciaId,
        string? codigoExpediente,
        DateOnly fechaLimite,
        int diasRestantes)
    {
        var cuando = diasRestantes == 1 ? "mañana" : $"en {diasRestantes} días";
        var fecha = FormatearFecha(fechaLimite);

        return tipoPlazo switch
        {
            TipoPlazoVencimiento.SubsanacionDocumental => new(
                TipoHitoNotificacion.RecordatorioPlazoBecario,
                Notificacion.CalcularPrioridadRecordatorio(diasRestantes),
                "Recordatorio: corrige tu documento",
                $"El plazo para corregir un documento de tu postulación {Codigo(codigoExpediente)} vence {cuando} ({fecha}).",
                "Carga el documento corregido antes de la fecha límite.",
                UrlMisPostulaciones,
                Notificacion.EntidadTipoDocumentoPostulacion,
                referenciaId),
            TipoPlazoVencimiento.AceptacionOferta => new(
                TipoHitoNotificacion.RecordatorioPlazoBecario,
                Notificacion.CalcularPrioridadRecordatorio(diasRestantes),
                "Recordatorio: responde tu oferta de beca",
                $"Tu oferta de beca vence {cuando} ({fecha}).",
                "Acepta o rechaza la oferta antes de la fecha límite.",
                UrlMisOfertas,
                Notificacion.EntidadTipoOfertaBeca,
                referenciaId),
            TipoPlazoVencimiento.EntregaReporteAcademico => new(
                TipoHitoNotificacion.RecordatorioPlazoBecario,
                Notificacion.CalcularPrioridadRecordatorio(diasRestantes),
                "Recordatorio: entrega tu reporte académico",
                $"El plazo para entregar tu reporte académico del periodo vence {cuando} ({fecha}).",
                "Carga tu reporte académico antes de la fecha límite para mantener tu beca al día.",
                UrlMisBecas,
                Notificacion.EntidadTipoBeca,
                referenciaId),
            TipoPlazoVencimiento.RevisionSuspension => new(
                TipoHitoNotificacion.RecordatorioPlazoBecario,
                Notificacion.CalcularPrioridadRecordatorio(diasRestantes),
                "Próxima revisión de la suspensión de tus desembolsos",
                $"La coordinación revisará la suspensión de tus desembolsos {cuando} ({fecha}).",
                "Consulta el motivo y los requisitos para reanudar los desembolsos en Mis becas.",
                UrlMisBecas,
                Notificacion.EntidadTipoBeca,
                referenciaId),
            TipoPlazoVencimiento.SolicitudRenovacion => new(
                TipoHitoNotificacion.RecordatorioPlazoBecario,
                Notificacion.CalcularPrioridadRecordatorio(diasRestantes),
                "Recordatorio: solicita la renovación de tu beca",
                $"La ventana para solicitar la renovación de tu beca cierra {cuando} ({fecha}).",
                "Envía tu solicitud de renovación antes de la fecha límite.",
                UrlMisBecas,
                Notificacion.EntidadTipoBeca,
                referenciaId),
            _ => throw new ArgumentOutOfRangeException(
                nameof(tipoPlazo),
                tipoPlazo,
                "El tipo de plazo no corresponde a un plazo del postulante o becario.")
        };
    }

    /// <summary>Cuerpo del correo: qué ocurrió, qué se espera y dónde hacerlo.</summary>
    public static string ComponerCuerpoCorreo(MensajeHitoPostulante mensaje)
    {
        ArgumentNullException.ThrowIfNull(mensaje);
        var cuerpo = $"{mensaje.Mensaje}\n\nQué debes hacer: {mensaje.AccionEsperada}";
        var seccion = NombreSeccion(mensaje.UrlAccion);
        return seccion is null
            ? cuerpo
            : $"{cuerpo}\n\nIngresa a la plataforma Ascenso, sección «{seccion}».";
    }

    private static string? NombreSeccion(string? urlAccion)
    {
        if (string.IsNullOrWhiteSpace(urlAccion))
        {
            return null;
        }

        if (urlAccion.StartsWith(UrlMisPostulaciones, StringComparison.Ordinal))
        {
            return "Mis postulaciones";
        }

        return urlAccion switch
        {
            UrlMisOfertas => "Mis ofertas",
            UrlMisBecas => "Mis becas",
            UrlMiPerfil => "Mi perfil",
            _ => urlAccion
        };
    }

    private static string Codigo(string? codigo) =>
        string.IsNullOrWhiteSpace(codigo) ? "en curso" : codigo.Trim();

    private static string Recortar(string? texto, int maximo)
    {
        var limpio = (texto ?? string.Empty).Trim();
        return limpio.Length <= maximo ? limpio : string.Concat(limpio.AsSpan(0, maximo - 1), "…");
    }
}
