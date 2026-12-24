using Ascenso.Auditoria.Domain.Reportes.Agregados;
using Ascenso.Auditoria.Domain.Reportes.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Configuraciones;

/// <summary>
/// Mapea <see cref="ExportacionReporteImpacto"/> a <c>audit.exportacion_reporte_impacto</c>.
/// </summary>
public sealed class ExportacionReporteImpactoConfiguracion : IEntityTypeConfiguration<ExportacionReporteImpacto>
{
    public void Configure(EntityTypeBuilder<ExportacionReporteImpacto> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("exportacion_reporte_impacto");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(e => e.FechaCreacion).HasColumnName("fecha_generacion").IsRequired();
        builder.Property(e => e.UsuarioAutorId).HasColumnName("generado_por_usuario_id").IsRequired();
        builder.Property(e => e.CorrelacionId).HasColumnName("correlacion_id").IsRequired();
        builder.Property(e => e.DonanteId).HasColumnName("donante_id").IsRequired();
        builder.Property(e => e.PeriodoAcademicoId).HasColumnName("periodo_academico_id");
        builder.Property(e => e.ProgramaBecaId).HasColumnName("programa_beca_id");
        builder.Property(e => e.Formato)
            .HasColumnName("formato")
            .HasMaxLength(10)
            .HasConversion(new ValueConverter<FormatoExportacion, string>(
                valor => valor.ACodigo(),
                codigo => CodigoFormatoExportacion.DesdeCodigo(codigo)))
            .IsRequired();
        builder.Property(e => e.FechaCorteDatos).HasColumnName("fecha_corte_datos").IsRequired();
        builder.Property(e => e.HashSha256).HasColumnName("hash_sha256").HasMaxLength(ExportacionReporteImpacto.LongitudHash).IsFixedLength().IsRequired();
        builder.Property(e => e.TamanioBytes).HasColumnName("tamanio_bytes").IsRequired();
        builder.Property(e => e.NumeroBecarios).HasColumnName("numero_becarios").IsRequired();
        builder.Property(e => e.IncluyeCasosIndividuales).HasColumnName("incluye_casos_individuales").IsRequired();
        builder.Property(e => e.SelloInstitucionalIncluido).HasColumnName("sello_institucional_incluido").IsRequired();

        builder.HasIndex(e => new { e.DonanteId, e.FechaCreacion }).HasDatabaseName("ix_exportacion_impacto_donante_fecha");
        builder.HasIndex(e => e.UsuarioAutorId).HasDatabaseName("ix_exportacion_impacto_usuario");
    }
}
