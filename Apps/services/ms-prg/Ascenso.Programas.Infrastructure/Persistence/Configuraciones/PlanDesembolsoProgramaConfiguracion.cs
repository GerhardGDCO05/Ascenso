using Ascenso.Programas.Domain.Enums;
using Ascenso.Programas.Domain.Programas.Entidades;
using Ascenso.Programas.Domain.Universidades.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ascenso.Programas.Infrastructure.Persistence.Configuraciones;

internal sealed class PlanDesembolsoProgramaConfiguracion : IEntityTypeConfiguration<PlanDesembolsoPrograma>
{
    public void Configure(EntityTypeBuilder<PlanDesembolsoPrograma> builder)
    {
        builder.ToTable("planes_desembolso_programa", tabla =>
        {
            tabla.HasCheckConstraint(
                "ck_planes_desembolso_frecuencia_valida",
                $"frecuencia IN ({ConfiguracionPersistencia.ValoresSql<FrecuenciaDesembolso>()})");
            tabla.HasCheckConstraint(
                "ck_planes_desembolso_destinatario_valido",
                $"destinatario IN ({ConfiguracionPersistencia.ValoresSql<DestinatarioPago>()})");
            tabla.HasCheckConstraint(
                "ck_planes_desembolso_fechas_validas",
                "fecha_fin >= fecha_inicio");
        });

        builder.HasKey(plan => plan.Id).HasName("pk_planes_desembolso_programa");

        ConfiguracionPersistencia.ConfigurarEntidadAuditable(builder);

        builder.Property(plan => plan.ProgramaBecaId)
            .HasColumnName("programa_beca_id")
            .HasColumnType("uuid")
            .IsRequired();

        builder.Property(plan => plan.PeriodoAcademicoId)
            .HasColumnName("periodo_academico_id")
            .HasColumnType("uuid")
            .IsRequired();

        builder.Property(plan => plan.Frecuencia)
            .HasColumnName("frecuencia")
            .ComoCodigoEnum()
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(plan => plan.Destinatario)
            .HasColumnName("destinatario")
            .ComoCodigoEnum()
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(plan => plan.FechaInicio)
            .HasColumnName("fecha_inicio")
            .HasColumnType("date")
            .IsRequired();

        builder.Property(plan => plan.FechaFin)
            .HasColumnName("fecha_fin")
            .HasColumnType("date")
            .IsRequired();

        builder.Property(plan => plan.CostoMatriculaReferenciaId)
            .HasColumnName("costo_matricula_referencia_id")
            .HasColumnType("uuid");

        builder.Property(plan => plan.RequiereNuevaFirma)
            .HasColumnName("requiere_nueva_firma")
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(plan => plan.UrlPlantillaCompromiso)
            .HasColumnName("url_plantilla_compromiso")
            .HasMaxLength(2048);

        builder.Property(plan => plan.Activo)
            .HasColumnName("activo")
            .IsRequired();

        builder.HasOne<CostoMatriculaReferencia>()
            .WithMany()
            .HasForeignKey(plan => plan.CostoMatriculaReferenciaId)
            .HasConstraintName("fk_planes_desembolso_programa_costo_matricula")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(plan => plan.Cuotas)
            .WithOne()
            .HasForeignKey(cuota => cuota.PlanDesembolsoProgramaId)
            .HasConstraintName("fk_cuotas_plan_desembolso_plan")
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(plan => plan.Cuotas)
            .HasField("_cuotas")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(plan => new { plan.ProgramaBecaId, plan.PeriodoAcademicoId })
            .IsUnique()
            .HasDatabaseName("ux_planes_desembolso_programa_periodo");
    }
}
