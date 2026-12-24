using Ascenso.Auditoria.Domain.AuditoriaExterna.Agregados;
using Ascenso.Auditoria.Domain.Reportes.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Configuraciones;

/// <summary>
/// Mapea <see cref="ExportacionAuditoriaExterna"/> a <c>audit.exportacion_auditoria_externa</c>.
/// </summary>
public sealed class ExportacionAuditoriaExternaConfiguracion : IEntityTypeConfiguration<ExportacionAuditoriaExterna>
{
    public void Configure(EntityTypeBuilder<ExportacionAuditoriaExterna> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("exportacion_auditoria_externa");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(e => e.PlantillaId).HasColumnName("plantilla_id").IsRequired();
        builder.Property(e => e.PeriodosAcademicosIds).HasColumnName("periodos_academicos_ids").IsRequired();
        builder.Property(e => e.FormatoResumen)
            .HasColumnName("formato_resumen")
            .HasMaxLength(10)
            .HasConversion(new ValueConverter<FormatoExportacion, string>(
                valor => valor.ACodigo(),
                codigo => CodigoFormatoExportacion.DesdeCodigo(codigo)))
            .IsRequired();
        builder.Property(e => e.FechaCorteDatos).HasColumnName("fecha_corte_datos").IsRequired();
        builder.Property(e => e.Verificado2FAEnSolicitud).HasColumnName("verificado_2fa_en_solicitud").IsRequired();
        builder.Property(e => e.SumatoriaDesembolsosVerificada).HasColumnName("sumatoria_desembolsos_verificada").IsRequired();
        builder.Property(e => e.NetoDesembolsadoPorMoneda).HasColumnName("neto_desembolsado_por_moneda").HasMaxLength(500).IsRequired();
        builder.Property(e => e.NumeroMovimientos).HasColumnName("numero_movimientos").IsRequired();
        builder.Property(e => e.NumeroBecarios).HasColumnName("numero_becarios").IsRequired();
        builder.Property(e => e.HashSha256).HasColumnName("hash_sha256").HasMaxLength(ExportacionAuditoriaExterna.LongitudHash).IsFixedLength().IsRequired();
        builder.Property(e => e.TamanioBytes).HasColumnName("tamanio_bytes").IsRequired();
        builder.Property(e => e.FechaCreacion).HasColumnName("fecha_generacion").IsRequired();
        builder.Property(e => e.UsuarioAutorId).HasColumnName("generado_por_usuario_id").IsRequired();
        builder.Property(e => e.CorrelacionId).HasColumnName("correlacion_id").IsRequired();

        builder.HasOne<PlantillaExportacionAuditoria>()
            .WithMany()
            .HasForeignKey(e => e.PlantillaId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_exportacion_auditoria_plantilla");
        builder.HasIndex(e => new { e.PlantillaId, e.FechaCreacion }).HasDatabaseName("ix_exportacion_auditoria_plantilla_fecha");

        builder.ToTable(tabla =>
        {
            tabla.HasCheckConstraint("ck_exportacion_auditoria_2fa", "verificado_2fa_en_solicitud = true");
            tabla.HasCheckConstraint("ck_exportacion_auditoria_sumatoria", "sumatoria_desembolsos_verificada = true");
        });
    }
}
