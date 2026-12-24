using Ascenso.Plataforma.Domain.Comunicaciones.Agregados;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;

namespace Ascenso.Plataforma.Application.Comunicaciones.DTOs;

internal static class ComunicacionesMapeador
{
    public static NotificacionDto Mapear(Notificacion notificacion) =>
        new(
            notificacion.Id,
            FormatearTipoHito(notificacion.TipoHito),
            FormatearCanal(notificacion.Canal),
            FormatearPrioridad(notificacion.Prioridad),
            FormatearEstadoEnvio(notificacion.EstadoEnvio),
            notificacion.Titulo,
            notificacion.Mensaje,
            notificacion.AccionEsperada,
            notificacion.UrlAccion,
            notificacion.EntidadTipo,
            notificacion.EntidadId,
            notificacion.Leida,
            notificacion.FechaEnvio,
            notificacion.FechaLectura,
            notificacion.FechaCreacion);

    public static ConfiguracionRecordatorioDto Mapear(ConfiguracionRecordatorio configuracion) =>
        new(
            configuracion.ProgramaBecaId,
            FormatearTipoPlazo(configuracion.TipoPlazo),
            configuracion.DiasAnticipacion,
            configuracion.Activo,
            EsPorDefecto: false,
            configuracion.FechaUltimaModificacion);

    public static ConfiguracionRecordatorioDto MapearPorDefecto(Guid programaBecaId, TipoPlazoVencimiento tipoPlazo) =>
        new(
            programaBecaId,
            FormatearTipoPlazo(tipoPlazo),
            ConfiguracionRecordatorio.DiasAnticipacionPorDefecto,
            Activo: true,
            EsPorDefecto: true,
            FechaUltimaModificacion: null);

    public static string FormatearTipoPlazo(TipoPlazoVencimiento tipo) => tipo switch
    {
        TipoPlazoVencimiento.EvaluacionComite => "EVALUACION_COMITE",
        TipoPlazoVencimiento.EntregaReporteAcademico => "ENTREGA_REPORTE_ACADEMICO",
        _ => throw new InvalidOperationException($"Tipo de plazo no soportado: {tipo}.")
    };

    private static string FormatearTipoHito(TipoHitoNotificacion tipo) => tipo switch
    {
        TipoHitoNotificacion.AsignacionComite => "ASIGNACION_COMITE",
        TipoHitoNotificacion.RecordatorioEvaluacionComite => "RECORDATORIO_EVALUACION_COMITE",
        TipoHitoNotificacion.ReporteAcademicoEntregado => "REPORTE_ACADEMICO_ENTREGADO",
        TipoHitoNotificacion.AlertaReporteAcademicoTardio => "ALERTA_REPORTE_ACADEMICO_TARDIO",
        TipoHitoNotificacion.EvaluacionPermanenciaIncumplimiento => "EVALUACION_PERMANENCIA_INCUMPLIMIENTO",
        TipoHitoNotificacion.ConsecuenciaPermanenciaAplicada => "CONSECUENCIA_PERMANENCIA_APLICADA",
        _ => throw new InvalidOperationException($"Tipo de hito no soportado: {tipo}.")
    };

    private static string FormatearCanal(CanalNotificacion canal) => canal switch
    {
        CanalNotificacion.CorreoEInterna => "CORREO_E_INTERNA",
        _ => throw new InvalidOperationException($"Canal no soportado: {canal}.")
    };

    private static string FormatearPrioridad(PrioridadNotificacion prioridad) => prioridad switch
    {
        PrioridadNotificacion.Normal => "NORMAL",
        PrioridadNotificacion.Alta => "ALTA",
        _ => throw new InvalidOperationException($"Prioridad no soportada: {prioridad}.")
    };

    private static string FormatearEstadoEnvio(EstadoEnvioNotificacion estado) => estado switch
    {
        EstadoEnvioNotificacion.Pendiente => "PENDIENTE",
        EstadoEnvioNotificacion.Enviada => "ENVIADA",
        EstadoEnvioNotificacion.Fallida => "FALLIDA",
        _ => throw new InvalidOperationException($"Estado de envío no soportado: {estado}.")
    };
}
