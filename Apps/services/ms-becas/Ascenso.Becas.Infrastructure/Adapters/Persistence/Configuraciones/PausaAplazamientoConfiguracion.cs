using Ascenso.Becas.Domain.Enums;
using Ascenso.Becas.Domain.Otorgamiento.Agregados;
using Ascenso.Becas.Domain.Pausas.Agregados;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ascenso.Becas.Infrastructure.Adapters.Persistence.Configuraciones;

internal sealed class PausaAplazamientoConfiguracion
    : IEntityTypeConfiguration<PausaAplazamiento>
{
    public void Configure(EntityTypeBuilder<PausaAplazamiento> builder)
    {
        builder.ToTable("pausa_aplazamiento", tabla =>
        {
            tabla.HasCheckConstraint("ck_pausa_estado",
                $"estado IN ({ConfiguracionPersistencia.ValoresSql<EstadoPausa>()})");
            tabla.HasCheckConstraint("ck_pausa_tipo",
                $"tipo_pausa IN ({ConfiguracionPersistencia.ValoresSql<TipoPausa>()})");
            tabla.HasCheckConstraint("ck_pausa_duracion",
                "duracion_periodos_solicitada > 0");
            tabla.HasCheckConstraint("ck_pausa_fechas",
                "fecha_fin_estimada >= fecha_inicio AND (fecha_fin_real IS NULL OR fecha_fin_real >= fecha_inicio) AND (fecha_revision_obligatoria IS NULL OR (fecha_revision_obligatoria >= fecha_inicio AND fecha_revision_obligatoria <= fecha_fin_estimada))");
            tabla.HasCheckConstraint("ck_pausa_soporte",
                "char_length(hash_documento_soporte_sha256) = 64 AND tamanio_documento_soporte_bytes > 0 AND tipo_mime_documento_soporte = 'application/pdf'");
            tabla.HasCheckConstraint("ck_pausa_aprobacion",
                "(estado <> 'APROBADA_ACTIVA' AND estado <> 'REACTIVADA') OR (fecha_aprobacion IS NOT NULL AND aprobado_por_coordinador_id IS NOT NULL AND suspension_desembolso_id IS NOT NULL)");
        });
        builder.HasKey(pausa => pausa.Id).HasName("pk_pausa_aplazamiento");
        builder.Ignore(pausa => pausa.EventosDominio);
        ConfiguracionPersistencia.ConfigurarAuditoria(builder);

        builder.Property(pausa => pausa.NumeroSolicitud)
            .HasColumnName("numero_solicitud").HasMaxLength(80).IsRequired();
        builder.Property(pausa => pausa.BecaId)
            .HasColumnName("beca_id").HasColumnType("uuid");
        builder.Property(pausa => pausa.TipoPausa)
            .HasColumnName("tipo_pausa").ComoCodigoEnum().HasMaxLength(30);
        builder.Property(pausa => pausa.Motivo)
            .HasColumnName("motivo").HasMaxLength(2000).IsRequired();
        builder.Property(pausa => pausa.JustificacionDictamen)
            .HasColumnName("justificacion_dictamen").HasMaxLength(2000);
        builder.Property(pausa => pausa.FechaInicio)
            .HasColumnName("fecha_inicio").HasColumnType("date");
        builder.Property(pausa => pausa.FechaFinEstimada)
            .HasColumnName("fecha_fin_estimada").HasColumnType("date");
        builder.Property(pausa => pausa.FechaFinReal)
            .HasColumnName("fecha_fin_real").HasColumnType("date");
        builder.Property(pausa => pausa.FechaRevisionObligatoria)
            .HasColumnName("fecha_revision_obligatoria").HasColumnType("date");
        builder.Property(pausa => pausa.DuracionPeriodosSolicitada)
            .HasColumnName("duracion_periodos_solicitada");
        builder.Property(pausa => pausa.UrlDocumentoSoporteFirebase)
            .HasColumnName("url_documento_soporte_firebase").HasMaxLength(2048).IsRequired();
        builder.Property(pausa => pausa.HashDocumentoSoporteSha256)
            .HasColumnName("hash_documento_soporte_sha256").HasMaxLength(64).IsRequired();
        builder.Property(pausa => pausa.TamanioDocumentoSoporteBytes)
            .HasColumnName("tamanio_documento_soporte_bytes");
        builder.Property(pausa => pausa.TipoMimeDocumentoSoporte)
            .HasColumnName("tipo_mime_documento_soporte").HasMaxLength(100).IsRequired();
        builder.Property(pausa => pausa.Estado)
            .HasColumnName("estado").ComoCodigoEnum().HasMaxLength(30);
        builder.Property(pausa => pausa.RequisitosReactivacion)
            .HasColumnName("requisitos_reactivacion").HasMaxLength(2000);
        builder.Property(pausa => pausa.ReporteAcademicoReactivacionId)
            .HasColumnName("reporte_academico_reactivacion_id").HasColumnType("uuid");
        builder.Property(pausa => pausa.EvaluacionPermanenciaReactivacionId)
            .HasColumnName("evaluacion_permanencia_reactivacion_id").HasColumnType("uuid");
        builder.Property(pausa => pausa.SolicitadoPorUsuarioId)
            .HasColumnName("solicitado_por_usuario_id").HasColumnType("uuid");
        builder.Property(pausa => pausa.AprobadoPorCoordinadorId)
            .HasColumnName("aprobado_por_coordinador_id").HasColumnType("uuid");
        builder.Property(pausa => pausa.FechaSolicitud)
            .HasColumnName("fecha_solicitud").HasColumnType("timestamptz");
        builder.Property(pausa => pausa.FechaAprobacion)
            .HasColumnName("fecha_aprobacion").HasColumnType("timestamptz");
        builder.Property(pausa => pausa.SuspensionDesembolsoId)
            .HasColumnName("suspension_desembolso_id").HasColumnType("uuid");

        builder.HasOne<Beca>().WithMany()
            .HasForeignKey(pausa => pausa.BecaId)
            .HasConstraintName("fk_pausa_aplazamiento_beca")
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(pausa => pausa.NumeroSolicitud)
            .IsUnique().HasDatabaseName("ux_pausa_numero_solicitud");
        builder.HasIndex(pausa => pausa.BecaId)
            .IsUnique()
            .HasFilter("estado IN ('SOLICITADA', 'EN_REVISION', 'APROBADA_ACTIVA')")
            .HasDatabaseName("ux_pausa_abierta_por_beca");
    }
}
