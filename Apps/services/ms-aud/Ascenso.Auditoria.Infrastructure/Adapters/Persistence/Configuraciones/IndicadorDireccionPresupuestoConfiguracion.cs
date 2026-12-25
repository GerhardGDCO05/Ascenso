using Ascenso.Auditoria.Domain.Indicadores.Agregados;
using Ascenso.Auditoria.Domain.Indicadores.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Configuraciones;

/// <summary>
/// Mapea <see cref="IndicadorDireccionPresupuesto"/> a <c>audit.indicador_direccion_presupuesto</c> (RF-40).
/// </summary>
public sealed class IndicadorDireccionPresupuestoConfiguracion : IEntityTypeConfiguration<IndicadorDireccionPresupuesto>
{
    public void Configure(EntityTypeBuilder<IndicadorDireccionPresupuesto> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("indicador_direccion_presupuesto");
        builder.HasKey(p => p.Id);

        builder.Property(p => p.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();
        builder.Property(p => p.IndicadorDireccionId)
            .HasColumnName("indicador_direccion_id")
            .IsRequired();
        builder.Property(p => p.ProgramaBecaId)
            .HasColumnName("programa_beca_id")
            .IsRequired();
        builder.Property(p => p.PeriodoAcademicoId)
            .HasColumnName("periodo_academico_id")
            .IsRequired();
        builder.Property(p => p.Moneda)
            .HasColumnName("moneda")
            .HasMaxLength(3)
            .IsFixedLength()
            .IsRequired();
        builder.Property(p => p.PresupuestoGestionado)
            .HasColumnName("presupuesto_gestionado")
            .HasPrecision(18, 2)
            .IsRequired();
        builder.Property(p => p.PresupuestoEjecutado)
            .HasColumnName("presupuesto_ejecutado")
            .HasPrecision(18, 2)
            .IsRequired();
        builder.Property(p => p.PresupuestoComprometido)
            .HasColumnName("presupuesto_comprometido")
            .HasPrecision(18, 2)
            .IsRequired();
        builder.Property(p => p.PresupuestoDisponible)
            .HasColumnName("presupuesto_disponible")
            .HasPrecision(18, 2)
            .IsRequired();
        builder.Property(p => p.UltimaActualizacionTiempoReal)
            .HasColumnName("ultima_actualizacion_tiempo_real")
            .IsRequired();
        builder.Property(p => p.FechaCreacion)
            .HasColumnName("fecha_creacion")
            .IsRequired();
        builder.Property(p => p.UsuarioCreacionId)
            .HasColumnName("usuario_creacion_id")
            .IsRequired();
        builder.Property(p => p.FechaUltimaModificacion)
            .HasColumnName("fecha_ultima_modificacion")
            .IsRequired();
        builder.Property(p => p.UsuarioModificacionId)
            .HasColumnName("usuario_modificacion_id")
            .IsRequired();
        builder.Property(p => p.Version)
            .HasColumnName("version")
            .IsConcurrencyToken()
            .IsRequired();

        builder.HasOne<IndicadorDireccion>()
            .WithMany()
            .HasForeignKey(p => p.IndicadorDireccionId)
            .HasConstraintName("fk_indicador_direccion_presupuesto_indicador")
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(p => new { p.ProgramaBecaId, p.PeriodoAcademicoId, p.Moneda })
            .IsUnique()
            .HasDatabaseName("ux_indicador_direccion_presupuesto_programa_periodo_moneda");
        builder.HasIndex(p => new { p.IndicadorDireccionId, p.Moneda })
            .HasDatabaseName("ix_indicador_direccion_presupuesto_indicador_moneda");

        builder.ToTable(tabla =>
        {
            tabla.HasCheckConstraint("ck_indicador_presupuesto_comprometido_no_negativo", "presupuesto_comprometido >= 0");
            tabla.HasCheckConstraint("ck_indicador_presupuesto_disponible_no_negativo", "presupuesto_disponible >= 0");
            tabla.HasCheckConstraint("ck_indicador_presupuesto_ejecutado_no_negativo", "presupuesto_ejecutado >= 0");
            tabla.HasCheckConstraint("ck_indicador_presupuesto_gestionado_no_negativo", "presupuesto_gestionado >= 0");
            tabla.HasCheckConstraint("ck_indicador_presupuesto_moneda_iso", "moneda ~ '^[A-Z]{3}$'");
        });
    }
}
