using Ascenso.Plataforma.Domain.Comunicaciones.Agregados;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ascenso.Plataforma.Infrastructure.Persistence.Configuraciones;

internal sealed class NotificacionConfiguracion : IEntityTypeConfiguration<Notificacion>
{
    public void Configure(EntityTypeBuilder<Notificacion> builder)
    {
        builder.ToTable("notificaciones", PlataformaDbContext.Esquema);

        builder.HasKey(n => n.Id);
        builder.Property(n => n.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(n => n.UsuarioDestinatarioId)
            .HasColumnName("usuario_destinatario_id")
            .IsRequired();

        builder.Property(n => n.TipoHito)
            .HasColumnName("tipo_hito")
            .HasMaxLength(50)
            .HasConversion(
                valor => FormatearTipoHito(valor),
                texto => ParsearTipoHito(texto))
            .IsRequired();

        builder.Property(n => n.Canal)
            .HasColumnName("canal")
            .HasMaxLength(40)
            .HasConversion(
                valor => ConfiguracionRecordatorioConfiguracion.FormatearCanal(valor),
                texto => ConfiguracionRecordatorioConfiguracion.ParsearCanal(texto))
            .IsRequired();

        builder.Property(n => n.Prioridad)
            .HasColumnName("prioridad")
            .HasMaxLength(20)
            .HasConversion(
                valor => FormatearPrioridad(valor),
                texto => ParsearPrioridad(texto))
            .IsRequired();

        builder.Property(n => n.EstadoEnvio)
            .HasColumnName("estado_envio")
            .HasMaxLength(20)
            .HasConversion(
                valor => FormatearEstadoEnvio(valor),
                texto => ParsearEstadoEnvio(texto))
            .IsRequired();

        builder.Property(n => n.IntentosEnvio)
            .HasColumnName("intentos_envio")
            .IsRequired();

        builder.Property(n => n.DetalleErrorEnvio)
            .HasColumnName("detalle_error_envio")
            .HasMaxLength(Notificacion.LongitudMaximaDetalleError);

        builder.Property(n => n.Titulo)
            .HasColumnName("titulo")
            .HasMaxLength(Notificacion.LongitudMaximaTitulo)
            .IsRequired();

        builder.Property(n => n.Mensaje)
            .HasColumnName("mensaje")
            .HasMaxLength(Notificacion.LongitudMaximaMensaje)
            .IsRequired();

        builder.Property(n => n.AccionEsperada)
            .HasColumnName("accion_esperada")
            .HasMaxLength(Notificacion.LongitudMaximaAccionEsperada);

        builder.Property(n => n.UrlAccion)
            .HasColumnName("url_accion")
            .HasMaxLength(Notificacion.LongitudMaximaUrlAccion);

        builder.Property(n => n.EntidadTipo)
            .HasColumnName("entidad_tipo")
            .HasMaxLength(Notificacion.LongitudMaximaEntidadTipo)
            .IsRequired();

        builder.Property(n => n.EntidadId)
            .HasColumnName("entidad_id")
            .IsRequired();

        builder.Property(n => n.Leida)
            .HasColumnName("leida")
            .IsRequired();

        builder.Property(n => n.FechaEnvio)
            .HasColumnName("fecha_envio");

        builder.Property(n => n.FechaLectura)
            .HasColumnName("fecha_lectura");

        builder.Property(n => n.FechaCreacion)
            .HasColumnName("fecha_creacion")
            .IsRequired();

        builder.Property(n => n.UsuarioCreacionId)
            .HasColumnName("usuario_creacion_id")
            .IsRequired();

        builder.Property(n => n.FechaUltimaModificacion)
            .HasColumnName("fecha_ultima_modificacion")
            .IsRequired();

        builder.Property(n => n.UsuarioModificacionId)
            .HasColumnName("usuario_modificacion_id")
            .IsRequired();

        builder.Property(n => n.Version)
            .HasColumnName("version")
            .IsConcurrencyToken()
            .IsRequired();

        builder.Ignore(n => n.EventosDominio);

        builder.HasIndex(n => new { n.UsuarioDestinatarioId, n.Leida, n.FechaCreacion })
            .IsDescending(false, false, true)
            .HasDatabaseName("ix_notificaciones_bandeja_usuario");
    }

    private static string FormatearTipoHito(TipoHitoNotificacion valor) => valor switch
    {
        TipoHitoNotificacion.AsignacionComite => "ASIGNACION_COMITE",
        TipoHitoNotificacion.RecordatorioEvaluacionComite => "RECORDATORIO_EVALUACION_COMITE",
        TipoHitoNotificacion.ReporteAcademicoEntregado => "REPORTE_ACADEMICO_ENTREGADO",
        TipoHitoNotificacion.AlertaReporteAcademicoTardio => "ALERTA_REPORTE_ACADEMICO_TARDIO",
        TipoHitoNotificacion.EvaluacionPermanenciaIncumplimiento => "EVALUACION_PERMANENCIA_INCUMPLIMIENTO",
        TipoHitoNotificacion.ConsecuenciaPermanenciaAplicada => "CONSECUENCIA_PERMANENCIA_APLICADA",
        TipoHitoNotificacion.PostulacionRecibida => "POSTULACION_RECIBIDA",
        TipoHitoNotificacion.DocumentoPostulacionRechazado => "DOCUMENTO_POSTULACION_RECHAZADO",
        TipoHitoNotificacion.SubsanacionDocumentalReabierta => "SUBSANACION_DOCUMENTAL_REABIERTA",
        TipoHitoNotificacion.PostulacionElegible => "POSTULACION_ELEGIBLE",
        TipoHitoNotificacion.PostulacionNoElegible => "POSTULACION_NO_ELEGIBLE",
        TipoHitoNotificacion.OfertaBecaEmitida => "OFERTA_BECA_EMITIDA",
        TipoHitoNotificacion.BecaActivada => "BECA_ACTIVADA",
        TipoHitoNotificacion.DesembolsoConfirmado => "DESEMBOLSO_CONFIRMADO",
        TipoHitoNotificacion.DesembolsoFallido => "DESEMBOLSO_FALLIDO",
        TipoHitoNotificacion.BecaSuspendida => "BECA_SUSPENDIDA",
        TipoHitoNotificacion.BecaReactivada => "BECA_REACTIVADA",
        TipoHitoNotificacion.BecaRenovada => "BECA_RENOVADA",
        TipoHitoNotificacion.BecaFinalizada => "BECA_FINALIZADA",
        TipoHitoNotificacion.CompromisoBecarioRechazado => "COMPROMISO_BECARIO_RECHAZADO",
        TipoHitoNotificacion.RecordatorioPlazoBecario => "RECORDATORIO_PLAZO_BECARIO",
        _ => throw new InvalidOperationException($"Tipo de hito no soportado: {valor}.")
    };

    private static TipoHitoNotificacion ParsearTipoHito(string texto) => texto switch
    {
        "ASIGNACION_COMITE" => TipoHitoNotificacion.AsignacionComite,
        "RECORDATORIO_EVALUACION_COMITE" => TipoHitoNotificacion.RecordatorioEvaluacionComite,
        "REPORTE_ACADEMICO_ENTREGADO" => TipoHitoNotificacion.ReporteAcademicoEntregado,
        "ALERTA_REPORTE_ACADEMICO_TARDIO" => TipoHitoNotificacion.AlertaReporteAcademicoTardio,
        "EVALUACION_PERMANENCIA_INCUMPLIMIENTO" => TipoHitoNotificacion.EvaluacionPermanenciaIncumplimiento,
        "CONSECUENCIA_PERMANENCIA_APLICADA" => TipoHitoNotificacion.ConsecuenciaPermanenciaAplicada,
        "POSTULACION_RECIBIDA" => TipoHitoNotificacion.PostulacionRecibida,
        "DOCUMENTO_POSTULACION_RECHAZADO" => TipoHitoNotificacion.DocumentoPostulacionRechazado,
        "SUBSANACION_DOCUMENTAL_REABIERTA" => TipoHitoNotificacion.SubsanacionDocumentalReabierta,
        "POSTULACION_ELEGIBLE" => TipoHitoNotificacion.PostulacionElegible,
        "POSTULACION_NO_ELEGIBLE" => TipoHitoNotificacion.PostulacionNoElegible,
        "OFERTA_BECA_EMITIDA" => TipoHitoNotificacion.OfertaBecaEmitida,
        "BECA_ACTIVADA" => TipoHitoNotificacion.BecaActivada,
        "DESEMBOLSO_CONFIRMADO" => TipoHitoNotificacion.DesembolsoConfirmado,
        "DESEMBOLSO_FALLIDO" => TipoHitoNotificacion.DesembolsoFallido,
        "BECA_SUSPENDIDA" => TipoHitoNotificacion.BecaSuspendida,
        "BECA_REACTIVADA" => TipoHitoNotificacion.BecaReactivada,
        "BECA_RENOVADA" => TipoHitoNotificacion.BecaRenovada,
        "BECA_FINALIZADA" => TipoHitoNotificacion.BecaFinalizada,
        "COMPROMISO_BECARIO_RECHAZADO" => TipoHitoNotificacion.CompromisoBecarioRechazado,
        "RECORDATORIO_PLAZO_BECARIO" => TipoHitoNotificacion.RecordatorioPlazoBecario,
        _ => throw new InvalidOperationException($"Valor tipo_hito inválido en BD: '{texto}'.")
    };

    private static string FormatearPrioridad(PrioridadNotificacion valor) => valor switch
    {
        PrioridadNotificacion.Normal => "NORMAL",
        PrioridadNotificacion.Alta => "ALTA",
        _ => throw new InvalidOperationException($"Prioridad no soportada: {valor}.")
    };

    private static PrioridadNotificacion ParsearPrioridad(string texto) => texto switch
    {
        "NORMAL" => PrioridadNotificacion.Normal,
        "ALTA" => PrioridadNotificacion.Alta,
        _ => throw new InvalidOperationException($"Valor prioridad inválido en BD: '{texto}'.")
    };

    private static string FormatearEstadoEnvio(EstadoEnvioNotificacion valor) => valor switch
    {
        EstadoEnvioNotificacion.Pendiente => "PENDIENTE",
        EstadoEnvioNotificacion.Enviada => "ENVIADA",
        EstadoEnvioNotificacion.Fallida => "FALLIDA",
        _ => throw new InvalidOperationException($"Estado de envío no soportado: {valor}.")
    };

    private static EstadoEnvioNotificacion ParsearEstadoEnvio(string texto) => texto switch
    {
        "PENDIENTE" => EstadoEnvioNotificacion.Pendiente,
        "ENVIADA" => EstadoEnvioNotificacion.Enviada,
        "FALLIDA" => EstadoEnvioNotificacion.Fallida,
        _ => throw new InvalidOperationException($"Valor estado_envio inválido en BD: '{texto}'.")
    };
}
