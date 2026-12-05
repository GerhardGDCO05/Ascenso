using Ascenso.Postulaciones.Domain.Borradores.Agregados;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Postulantes.Agregados;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ascenso.Postulaciones.Infrastructure.Persistence.Configuraciones;

/// <summary>
/// Configuración de persistencia EF Core para el agregado <see cref="BorradorPostulacion"/>.
/// </summary>
internal sealed class BorradorPostulacionConfiguracion : IEntityTypeConfiguration<BorradorPostulacion>
{
    public void Configure(EntityTypeBuilder<BorradorPostulacion> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("borradores_postulacion", tabla =>
        {
            tabla.HasCheckConstraint(
                "ck_borradores_postulacion_estado_valido",
                $"estado IN ({ConfiguracionPersistencia.ValoresSql<EstadoBorrador>()})");
        });

        builder.HasKey(borrador => borrador.Id)
            .HasName("pk_borradores_postulacion");

        builder.Ignore(borrador => borrador.EventosDominio);

        ConfiguracionPersistencia.ConfigurarEntidadAuditable(builder);

        builder.Property(borrador => borrador.PostulanteId)
            .HasColumnName("postulante_id")
            .HasColumnType("uuid")
            .IsRequired();

        builder.Property(borrador => borrador.ConvocatoriaId)
            .HasColumnName("convocatoria_id")
            .HasColumnType("uuid")
            .IsRequired();

        builder.Property(borrador => borrador.ProgramaBecaId)
            .HasColumnName("programa_beca_id")
            .HasColumnType("uuid")
            .IsRequired();

        builder.Property(borrador => borrador.PeriodoAcademicoId)
            .HasColumnName("periodo_academico_id")
            .HasColumnType("uuid")
            .IsRequired();

        builder.Property(borrador => borrador.Estado)
            .HasColumnName("estado")
            .ComoCodigoEnum()
            .HasMaxLength(20)
            .IsRequired();

        builder.HasOne<Postulante>()
            .WithMany()
            .HasForeignKey(borrador => borrador.PostulanteId)
            .HasConstraintName("fk_borradores_postulacion_postulantes")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(borrador => borrador.Documentos)
            .WithOne()
            .HasForeignKey(documento => documento.BorradorPostulacionId)
            .HasConstraintName("fk_documentos_soporte_borrador_borradores_postulacion")
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(borrador => borrador.Documentos)
            .HasField("_documentos")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(borrador => new { borrador.PostulanteId, borrador.ConvocatoriaId })
            .IsUnique()
            .HasDatabaseName(TraductorExcepcionesPersistencia.IndiceBorradorPostulanteConvocatoriaUnico);
    }
}
