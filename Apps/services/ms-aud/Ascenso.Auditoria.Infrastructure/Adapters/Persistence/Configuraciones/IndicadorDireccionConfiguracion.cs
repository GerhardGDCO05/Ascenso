using Ascenso.Auditoria.Domain.Indicadores.Agregados;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Configuraciones;

/// <summary>
/// Mapea <see cref="IndicadorDireccion"/> a <c>audit.indicador_direccion</c> (RF-40).
/// </summary>
public sealed class IndicadorDireccionConfiguracion : IEntityTypeConfiguration<IndicadorDireccion>
{
    public void Configure(EntityTypeBuilder<IndicadorDireccion> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("indicador_direccion");
        builder.HasKey(i => i.Id);

        builder.Property(i => i.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();
        builder.Property(i => i.ProgramaBecaId)
            .HasColumnName("programa_beca_id")
            .IsRequired();
        builder.Property(i => i.PeriodoAcademicoId)
            .HasColumnName("periodo_academico_id")
            .IsRequired();
        builder.Property(i => i.PostulantesRecibidos)
            .HasColumnName("postulantes_recibidos")
            .IsRequired();
        builder.Property(i => i.PostulantesActivosCiclo)
            .HasColumnName("postulantes_activos_ciclo")
            .IsRequired();
        builder.Property(i => i.BecasActivadas)
            .HasColumnName("becas_activadas")
            .IsRequired();
        builder.Property(i => i.TasaAprobacionPorcentaje)
            .HasColumnName("tasa_aprobacion_porcentaje")
            .HasPrecision(5, 2)
            .IsRequired();
        builder.Property(i => i.BecariosEnRiesgoIncumplimiento)
            .HasColumnName("becarios_en_riesgo_incumplimiento")
            .IsRequired();
        builder.Property(i => i.UltimaActualizacionTiempoReal)
            .HasColumnName("ultima_actualizacion_tiempo_real")
            .IsRequired();
        builder.Property(i => i.FechaCreacion)
            .HasColumnName("fecha_creacion")
            .IsRequired();
        builder.Property(i => i.UsuarioCreacionId)
            .HasColumnName("usuario_creacion_id")
            .IsRequired();
        builder.Property(i => i.FechaUltimaModificacion)
            .HasColumnName("fecha_ultima_modificacion")
            .IsRequired();
        builder.Property(i => i.UsuarioModificacionId)
            .HasColumnName("usuario_modificacion_id")
            .IsRequired();
        builder.Property(i => i.Version)
            .HasColumnName("version")
            .IsConcurrencyToken()
            .IsRequired();

        builder.HasIndex(i => new { i.ProgramaBecaId, i.PeriodoAcademicoId })
            .IsUnique()
            .HasDatabaseName("ux_indicador_direccion_programa_periodo");
        builder.HasIndex(i => new { i.PeriodoAcademicoId, i.ProgramaBecaId })
            .HasDatabaseName("ix_indicador_direccion_periodo_programa");

        builder.ToTable(tabla =>
        {
            tabla.HasCheckConstraint("ck_indicador_direccion_becarios_riesgo_no_negativo", "becarios_en_riesgo_incumplimiento >= 0");
            tabla.HasCheckConstraint("ck_indicador_direccion_becas_activadas_no_negativo", "becas_activadas >= 0");
            tabla.HasCheckConstraint("ck_indicador_direccion_postulantes_activos_no_negativo", "postulantes_activos_ciclo >= 0");
            tabla.HasCheckConstraint("ck_indicador_direccion_postulantes_recibidos_no_negativo", "postulantes_recibidos >= 0");
            tabla.HasCheckConstraint("ck_indicador_direccion_tasa_rango", "tasa_aprobacion_porcentaje BETWEEN 0 AND 100");
        });
    }
}
