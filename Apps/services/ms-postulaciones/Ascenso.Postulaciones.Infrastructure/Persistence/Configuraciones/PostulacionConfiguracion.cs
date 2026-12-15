using Ascenso.Postulaciones.Domain.Borradores.Agregados;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Postulaciones.Agregados;
using Ascenso.Postulaciones.Domain.Postulantes.Agregados;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ascenso.Postulaciones.Infrastructure.Persistence.Configuraciones;

/// <summary>
/// Configuración de persistencia EF Core para el agregado <see cref="Postulacion"/>.
/// </summary>
internal sealed class PostulacionConfiguracion : IEntityTypeConfiguration<Postulacion>
{
    public void Configure(EntityTypeBuilder<Postulacion> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("postulaciones", tabla =>
        {
            tabla.HasCheckConstraint(
                "ck_postulaciones_estado_valido",
                $"estado IN ({ConfiguracionPersistencia.ValoresSql<EstadoPostulacion>()})");
            tabla.HasCheckConstraint(
                "ck_postulaciones_elegibilidad_automatica_valida",
                $"estado_elegibilidad_automatica IN ({ConfiguracionPersistencia.ValoresSql<EstadoElegibilidadAutomatica>()})");
            tabla.HasCheckConstraint(
                "ck_postulaciones_causa_no_elegibilidad_valida",
                $"causa_no_elegibilidad IS NULL OR causa_no_elegibilidad IN ({ConfiguracionPersistencia.ValoresSql<CausaNoElegibilidad>()})");
        });

        builder.HasKey(postulacion => postulacion.Id)
            .HasName("pk_postulaciones");

        builder.Ignore(postulacion => postulacion.EventosDominio);

        ConfiguracionPersistencia.ConfigurarEntidadAuditable(builder);

        builder.Property(postulacion => postulacion.CodigoPostulacion)
            .HasColumnName("codigo_postulacion")
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(postulacion => postulacion.BorradorPostulacionId)
            .HasColumnName("borrador_postulacion_id")
            .HasColumnType("uuid")
            .IsRequired();

        builder.Property(postulacion => postulacion.PostulanteId)
            .HasColumnName("postulante_id")
            .HasColumnType("uuid")
            .IsRequired();

        builder.Property(postulacion => postulacion.ConvocatoriaId)
            .HasColumnName("convocatoria_id")
            .HasColumnType("uuid")
            .IsRequired();

        builder.Property(postulacion => postulacion.ProgramaBecaId)
            .HasColumnName("programa_beca_id")
            .HasColumnType("uuid")
            .IsRequired();

        builder.Property(postulacion => postulacion.PeriodoAcademicoId)
            .HasColumnName("periodo_academico_id")
            .HasColumnType("uuid")
            .IsRequired();

        builder.Property(postulacion => postulacion.Estado)
            .HasColumnName("estado")
            .ComoCodigoEnum()
            .HasMaxLength(30)
            .IsRequired();

        builder.Property(postulacion => postulacion.EstadoElegibilidadAutomatica)
            .HasColumnName("estado_elegibilidad_automatica")
            .ComoCodigoEnum()
            .HasMaxLength(30)
            .IsRequired();

        builder.Property(postulacion => postulacion.CausaNoElegibilidad)
            .HasColumnName("causa_no_elegibilidad")
            .ComoCodigoEnumOpcional()
            .HasMaxLength(40);

        builder.Property(postulacion => postulacion.JustificacionUltimaReapertura)
            .HasColumnName("justificacion_ultima_reapertura")
            .HasMaxLength(1000);

        builder.Property(postulacion => postulacion.FechaUltimaReapertura)
            .HasColumnName("fecha_ultima_reapertura")
            .HasColumnType("timestamptz");

        builder.Property(postulacion => postulacion.FechaEnvio)
            .HasColumnName("fecha_envio")
            .HasColumnType("timestamptz")
            .IsRequired();

        builder.HasOne<Postulante>()
            .WithMany()
            .HasForeignKey(postulacion => postulacion.PostulanteId)
            .HasConstraintName("fk_postulaciones_postulantes")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<BorradorPostulacion>()
            .WithMany()
            .HasForeignKey(postulacion => postulacion.BorradorPostulacionId)
            .HasConstraintName("fk_postulaciones_borradores_postulacion")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(postulacion => postulacion.Documentos)
            .WithOne()
            .HasForeignKey(documento => documento.PostulacionId)
            .HasConstraintName("fk_documentos_postulacion_postulaciones")
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(postulacion => postulacion.Documentos)
            .HasField("_documentos")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasMany(postulacion => postulacion.VerificacionesElegibilidad)
            .WithOne()
            .HasForeignKey(verificacion => verificacion.PostulacionId)
            .HasConstraintName("fk_verificaciones_elegibilidad_postulaciones")
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(postulacion => postulacion.VerificacionesElegibilidad)
            .HasField("_verificacionesElegibilidad")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasMany(postulacion => postulacion.HistorialEstados)
            .WithOne()
            .HasForeignKey(historial => historial.PostulacionId)
            .HasConstraintName("fk_historial_estados_postulacion_postulaciones")
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(postulacion => postulacion.HistorialEstados)
            .HasField("_historialEstados")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(postulacion => new { postulacion.PostulanteId, postulacion.ConvocatoriaId })
            .IsUnique()
            .HasDatabaseName(TraductorExcepcionesPersistencia.IndicePostulacionPostulanteConvocatoriaUnico);

        builder.HasIndex(postulacion => postulacion.CodigoPostulacion)
            .IsUnique()
            .HasDatabaseName(TraductorExcepcionesPersistencia.IndicePostulacionCodigoUnico);
    }
}
