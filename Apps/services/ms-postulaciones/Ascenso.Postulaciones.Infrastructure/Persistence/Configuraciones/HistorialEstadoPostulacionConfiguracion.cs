using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Postulaciones.Agregados;
using Ascenso.Postulaciones.Domain.Postulaciones.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ascenso.Postulaciones.Infrastructure.Persistence.Configuraciones;

/// <summary>
/// Configuración de persistencia EF Core para el historial inmutable de estados
/// de cada <see cref="Postulacion"/>.
/// </summary>
internal sealed class HistorialEstadoPostulacionConfiguracion : IEntityTypeConfiguration<HistorialEstadoPostulacion>
{
    public void Configure(EntityTypeBuilder<HistorialEstadoPostulacion> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("historial_estados_postulacion", tabla =>
        {
            tabla.HasCheckConstraint(
                "ck_historial_estados_postulacion_estado_anterior_valido",
                $"estado_anterior IN ({ConfiguracionPersistencia.ValoresSql<EstadoPostulacion>()})");
            tabla.HasCheckConstraint(
                "ck_historial_estados_postulacion_estado_nuevo_valido",
                $"estado_nuevo IN ({ConfiguracionPersistencia.ValoresSql<EstadoPostulacion>()})");
        });

        builder.HasKey(historial => historial.Id)
            .HasName("pk_historial_estados_postulacion");

        builder.Ignore(historial => historial.FechaCambio);

        builder.Property(historial => historial.Id)
            .HasColumnName("id")
            .HasColumnType("uuid")
            .ValueGeneratedNever();

        builder.Property(historial => historial.PostulacionId)
            .HasColumnName("postulacion_id")
            .HasColumnType("uuid")
            .IsRequired();

        builder.Property(historial => historial.EstadoAnterior)
            .HasColumnName("estado_anterior")
            .ComoCodigoEnum()
            .HasMaxLength(30)
            .IsRequired();

        builder.Property(historial => historial.EstadoNuevo)
            .HasColumnName("estado_nuevo")
            .ComoCodigoEnum()
            .HasMaxLength(30)
            .IsRequired();

        builder.Property(historial => historial.Motivo)
            .HasColumnName("motivo")
            .HasMaxLength(1000)
            .IsRequired();

        builder.Property(historial => historial.UsuarioAutorId)
            .HasColumnName("usuario_actor_id")
            .HasColumnType("uuid")
            .IsRequired();

        builder.Property(historial => historial.CorrelacionId)
            .HasColumnName("correlacion_id")
            .HasColumnType("uuid")
            .IsRequired();

        builder.Property(historial => historial.FechaCreacion)
            .HasColumnName("fecha_cambio")
            .HasColumnType("timestamptz")
            .IsRequired();

        builder.HasIndex(historial => new { historial.PostulacionId, historial.FechaCreacion })
            .HasDatabaseName("ix_historial_estados_postulacion_postulacion_fecha");
    }
}
