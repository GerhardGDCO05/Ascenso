using Ascenso.Programas.Domain.Programas.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ascenso.Programas.Infrastructure.Persistence.Configuraciones;

internal sealed class CuotaPlanDesembolsoConfiguracion : IEntityTypeConfiguration<CuotaPlanDesembolso>
{
    public void Configure(EntityTypeBuilder<CuotaPlanDesembolso> builder)
    {
        builder.ToTable("cuotas_plan_desembolso", tabla =>
        {
            tabla.HasCheckConstraint("ck_cuotas_plan_desembolso_numero_positivo", "numero_cuota >= 1");
            tabla.HasCheckConstraint("ck_cuotas_plan_desembolso_monto_positivo", "monto > 0");
        });

        builder.HasKey(cuota => cuota.Id).HasName("pk_cuotas_plan_desembolso");

        ConfiguracionPersistencia.ConfigurarEntidadAuditable(builder);

        builder.Property(cuota => cuota.PlanDesembolsoProgramaId)
            .HasColumnName("plan_desembolso_programa_id")
            .HasColumnType("uuid")
            .IsRequired();

        builder.Property(cuota => cuota.NumeroCuota)
            .HasColumnName("numero_cuota")
            .IsRequired();

        builder.Property(cuota => cuota.FechaProgramada)
            .HasColumnName("fecha_programada")
            .HasColumnType("date")
            .IsRequired();

        builder.Property(cuota => cuota.Monto)
            .ComoDinero("monto")
            .IsRequired();

        builder.HasIndex(cuota => new { cuota.PlanDesembolsoProgramaId, cuota.NumeroCuota })
            .IsUnique()
            .HasDatabaseName("ux_cuotas_plan_desembolso_plan_numero");
    }
}
