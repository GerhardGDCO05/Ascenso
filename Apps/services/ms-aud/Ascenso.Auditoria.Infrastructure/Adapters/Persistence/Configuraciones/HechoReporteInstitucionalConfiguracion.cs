using Ascenso.Auditoria.Domain.Reportes.Agregados;
using Ascenso.Auditoria.Domain.Reportes.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Configuraciones;

/// <summary>
/// Mapea <see cref="HechoReporteInstitucional"/> a <c>audit.hecho_reporte_institucional</c>.
/// </summary>
public sealed class HechoReporteInstitucionalConfiguracion : IEntityTypeConfiguration<HechoReporteInstitucional>
{
    public void Configure(EntityTypeBuilder<HechoReporteInstitucional> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("hecho_reporte_institucional");
        builder.HasKey(h => h.Id);

        builder.Property(h => h.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(h => h.FechaCreacion).HasColumnName("fecha_recepcion").IsRequired();
        builder.Property(h => h.UsuarioAutorId).HasColumnName("usuario_autor_id").IsRequired();
        builder.Property(h => h.CorrelacionId).HasColumnName("correlacion_id").IsRequired();
        builder.Property(h => h.EventoOrigenId).HasColumnName("evento_origen_id").IsRequired();
        builder.Property(h => h.MicroservicioOrigen).HasColumnName("microservicio_origen").HasMaxLength(40).IsRequired();
        builder.Property(h => h.TipoHecho)
            .HasColumnName("tipo_hecho")
            .HasMaxLength(30)
            .HasConversion(new ValueConverter<TipoHechoReporte, string>(
                valor => valor.ACodigo(),
                codigo => CodigoTipoHechoReporte.DesdeCodigo(codigo)))
            .IsRequired();
        builder.Property(h => h.FechaHecho).HasColumnName("fecha_hecho").IsRequired();
        builder.Property(h => h.ProgramaBecaId).HasColumnName("programa_beca_id").IsRequired();
        builder.Property(h => h.PeriodoAcademicoId).HasColumnName("periodo_academico_id").IsRequired();
        builder.Property(h => h.UniversidadAliadaId).HasColumnName("universidad_aliada_id");
        builder.Property(h => h.CarreraId).HasColumnName("carrera_id");
        builder.Property(h => h.PostulanteEstudianteId).HasColumnName("postulante_estudiante_id");
        builder.Property(h => h.BecaId).HasColumnName("beca_id");
        builder.Property(h => h.Monto).HasColumnName("monto").HasPrecision(18, 2).IsRequired();
        builder.Property(h => h.Moneda).HasColumnName("moneda").HasMaxLength(3).IsFixedLength();
        builder.Property(h => h.DonanteId).HasColumnName("donante_id");
        builder.Property(h => h.RangoIngresoFamiliar).HasColumnName("rango_ingreso_familiar").HasMaxLength(HechoReporteInstitucional.LongitudMaximaRango);
        builder.Property(h => h.PromedioAcademico).HasColumnName("promedio_academico").HasPrecision(5, 2);

        builder.HasIndex(h => h.EventoOrigenId).IsUnique().HasDatabaseName("ux_hecho_reporte_evento_origen");
        builder.HasIndex(h => new { h.TipoHecho, h.PeriodoAcademicoId, h.ProgramaBecaId })
            .HasDatabaseName("ix_hecho_reporte_tipo_periodo_programa");
        builder.HasIndex(h => new { h.UniversidadAliadaId, h.CarreraId }).HasDatabaseName("ix_hecho_reporte_universidad_carrera");
        builder.HasIndex(h => h.BecaId).HasDatabaseName("ix_hecho_reporte_beca");
        builder.HasIndex(h => h.DonanteId).HasDatabaseName("ix_hecho_reporte_donante");

        builder.ToTable(tabla =>
        {
            tabla.HasCheckConstraint("ck_hecho_reporte_monto_no_negativo", "monto >= 0");
            tabla.HasCheckConstraint("ck_hecho_reporte_promedio_rango", "promedio_academico IS NULL OR promedio_academico BETWEEN 0 AND 20");
        });
    }
}
