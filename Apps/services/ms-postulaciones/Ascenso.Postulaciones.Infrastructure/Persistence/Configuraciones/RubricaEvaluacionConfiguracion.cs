using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Rubricas.Agregados;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ascenso.Postulaciones.Infrastructure.Persistence.Configuraciones;

/// <summary>
/// Configuración de persistencia EF Core para el agregado <see cref="RubricaEvaluacion"/>.
/// </summary>
internal sealed class RubricaEvaluacionConfiguracion : IEntityTypeConfiguration<RubricaEvaluacion>
{
    public void Configure(EntityTypeBuilder<RubricaEvaluacion> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("rubricas", tabla =>
        {
            tabla.HasCheckConstraint(
                "ck_rubricas_estado_valido",
                $"estado IN ({ConfiguracionPersistencia.ValoresSql<EstadoRubrica>()})");
            tabla.HasCheckConstraint(
                "ck_rubricas_motivo_bloqueo_valido",
                $"motivo_bloqueo IS NULL OR motivo_bloqueo IN ({ConfiguracionPersistencia.ValoresSql<MotivoBloqueoRubrica>()})");
            tabla.HasCheckConstraint(
                "ck_rubricas_bloqueo_coherente",
                "(estado = 'BLOQUEADA' AND motivo_bloqueo IS NOT NULL AND fecha_bloqueo IS NOT NULL) OR (estado IN ('BORRADOR', 'PUBLICADA') AND motivo_bloqueo IS NULL AND fecha_bloqueo IS NULL)");
            tabla.HasCheckConstraint(
                "ck_rubricas_origen_clonada_distinta",
                "rubrica_origen_clonada_id IS NULL OR rubrica_origen_clonada_id <> id");
        });

        builder.HasKey(rubrica => rubrica.Id)
            .HasName("pk_rubricas");

        builder.Ignore(rubrica => rubrica.EventosDominio);
        builder.Ignore(rubrica => rubrica.SumaPesos);
        builder.Ignore(rubrica => rubrica.DiferenciaPara100);

        ConfiguracionPersistencia.ConfigurarEntidadAuditable(builder);

        builder.Property(rubrica => rubrica.ProgramaBecaId)
            .HasColumnName("programa_beca_id")
            .HasColumnType("uuid")
            .IsRequired();

        builder.Property(rubrica => rubrica.ConvocatoriaId)
            .HasColumnName("convocatoria_id")
            .HasColumnType("uuid")
            .IsRequired();

        builder.Property(rubrica => rubrica.Nombre)
            .HasColumnName("nombre")
            .HasMaxLength(RubricaEvaluacion.LongitudMaximaNombre)
            .IsRequired();

        builder.Property(rubrica => rubrica.Estado)
            .HasColumnName("estado")
            .ComoCodigoEnum()
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(rubrica => rubrica.FechaPublicacion)
            .HasColumnName("fecha_publicacion")
            .HasColumnType("timestamptz");

        builder.Property(rubrica => rubrica.MotivoBloqueo)
            .HasColumnName("motivo_bloqueo")
            .ComoCodigoEnumOpcional()
            .HasMaxLength(30);

        builder.Property(rubrica => rubrica.FechaBloqueo)
            .HasColumnName("fecha_bloqueo")
            .HasColumnType("timestamptz");

        builder.Property(rubrica => rubrica.RubricaOrigenClonadaId)
            .HasColumnName("rubrica_origen_clonada_id")
            .HasColumnType("uuid");

        builder.HasOne<RubricaEvaluacion>()
            .WithMany()
            .HasForeignKey(rubrica => rubrica.RubricaOrigenClonadaId)
            .HasConstraintName("fk_rubricas_rubrica_origen_clonada")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(rubrica => rubrica.Criterios)
            .WithOne()
            .HasForeignKey(criterio => criterio.RubricaEvaluacionId)
            .HasConstraintName("fk_criterios_evaluacion_rubricas")
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(rubrica => rubrica.Criterios)
            .HasField("_criterios")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(rubrica => new { rubrica.ProgramaBecaId, rubrica.ConvocatoriaId })
            .IsUnique()
            .HasDatabaseName("ux_rubricas_programa_convocatoria");

        builder.HasIndex(rubrica => rubrica.RubricaOrigenClonadaId)
            .HasDatabaseName("ix_rubricas_rubrica_origen_clonada_id");
    }
}
