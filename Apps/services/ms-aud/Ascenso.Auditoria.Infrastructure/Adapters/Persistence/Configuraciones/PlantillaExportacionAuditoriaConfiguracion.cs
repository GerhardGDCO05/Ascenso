using Ascenso.Auditoria.Domain.AuditoriaExterna.Agregados;
using Ascenso.Auditoria.Domain.Reportes.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Configuraciones;

/// <summary>
/// Mapea <see cref="PlantillaExportacionAuditoria"/> a <c>audit.plantilla_exportacion_auditoria</c>.
/// Los filtros se guardan como arreglos <c>uuid[]</c> de PostgreSQL.
/// </summary>
public sealed class PlantillaExportacionAuditoriaConfiguracion : IEntityTypeConfiguration<PlantillaExportacionAuditoria>
{
    public void Configure(EntityTypeBuilder<PlantillaExportacionAuditoria> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("plantilla_exportacion_auditoria");
        builder.HasKey(p => p.Id);
        builder.Ignore(p => p.EventosDominio);

        builder.Property(p => p.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(p => p.NombrePlantilla).HasColumnName("nombre_plantilla").HasMaxLength(PlantillaExportacionAuditoria.LongitudMaximaNombre).IsRequired();
        builder.Property(p => p.PeriodosAcademicosIds).HasColumnName("periodos_academicos_ids").IsRequired();
        builder.Property(p => p.ProgramasIds).HasColumnName("programas_ids").IsRequired();
        builder.Property(p => p.DonantesIds).HasColumnName("donantes_ids").IsRequired();
        builder.Property(p => p.UniversidadesIds).HasColumnName("universidades_ids").IsRequired();
        builder.Property(p => p.IncluirResumenFondosDesembolsados).HasColumnName("incluir_resumen_fondos_desembolsados").IsRequired();
        builder.Property(p => p.IncluirNominasBecarios).HasColumnName("incluir_nominas_becarios").IsRequired();
        builder.Property(p => p.IncluirRespaldosContables).HasColumnName("incluir_respaldos_contables").IsRequired();
        builder.Property(p => p.FormatoPreferido)
            .HasColumnName("formato_preferido")
            .HasMaxLength(10)
            .HasConversion(new ValueConverter<FormatoExportacion, string>(
                valor => valor.ACodigo(),
                codigo => CodigoFormatoExportacion.DesdeCodigo(codigo)))
            .IsRequired();
        builder.Property(p => p.Activa).HasColumnName("activa").IsRequired();
        builder.Property(p => p.FechaCreacion).HasColumnName("fecha_creacion").IsRequired();
        builder.Property(p => p.UsuarioCreacionId).HasColumnName("creado_por_usuario_id").IsRequired();
        builder.Property(p => p.FechaUltimaModificacion).HasColumnName("fecha_ultima_modificacion").IsRequired();
        builder.Property(p => p.UsuarioModificacionId).HasColumnName("usuario_modificacion_id").IsRequired();
        builder.Property(p => p.Version).HasColumnName("version").IsConcurrencyToken().IsRequired();

        builder.HasIndex(p => p.NombrePlantilla)
            .IsUnique()
            .HasFilter("activa = true")
            .HasDatabaseName("ux_plantilla_exportacion_nombre_activa");

        builder.ToTable(tabla => tabla.HasCheckConstraint(
            "ck_plantilla_exportacion_con_periodo",
            "cardinality(periodos_academicos_ids) > 0"));
    }
}
