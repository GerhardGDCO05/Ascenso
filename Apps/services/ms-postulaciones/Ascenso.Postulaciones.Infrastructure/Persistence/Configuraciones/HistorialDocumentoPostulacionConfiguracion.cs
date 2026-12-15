using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Postulaciones.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ascenso.Postulaciones.Infrastructure.Persistence.Configuraciones;

/// <summary>
/// Configuración de persistencia EF Core para el historial inmutable de versiones
/// de cada <see cref="DocumentoPostulacion"/>.
/// </summary>
internal sealed class HistorialDocumentoPostulacionConfiguracion : IEntityTypeConfiguration<HistorialDocumentoPostulacion>
{
    public void Configure(EntityTypeBuilder<HistorialDocumentoPostulacion> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("historial_documentos_postulacion", tabla =>
        {
            tabla.HasCheckConstraint(
                "ck_historial_documentos_postulacion_estado_valido",
                $"estado IN ({ConfiguracionPersistencia.ValoresSql<EstadoDocumentoPostulacion>()})");
            tabla.HasCheckConstraint(
                "ck_historial_documentos_postulacion_version_valida",
                "numero_version > 0");
            tabla.HasCheckConstraint(
                "ck_historial_documentos_postulacion_tamanio_valido",
                "tamanio_bytes > 0 AND tamanio_bytes <= 5242880");
        });

        builder.HasKey(historial => historial.Id)
            .HasName("pk_historial_documentos_postulacion");

        builder.Property(historial => historial.Id)
            .HasColumnName("id")
            .HasColumnType("uuid")
            .ValueGeneratedNever();

        builder.Property(historial => historial.DocumentoPostulacionId)
            .HasColumnName("documento_postulacion_id")
            .HasColumnType("uuid")
            .IsRequired();

        builder.Property(historial => historial.NumeroVersion)
            .HasColumnName("numero_version")
            .IsRequired();

        builder.Property(historial => historial.NombreArchivoOriginal)
            .HasColumnName("nombre_archivo_original")
            .HasMaxLength(255)
            .IsRequired();

        builder.Property(historial => historial.TipoMime)
            .HasColumnName("tipo_mime")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(historial => historial.TamanioBytes)
            .HasColumnName("tamanio_bytes")
            .IsRequired();

        builder.Property(historial => historial.RutaAlmacenamiento)
            .HasColumnName("ruta_almacenamiento")
            .HasMaxLength(500)
            .IsRequired();

        builder.Property(historial => historial.HashSha256)
            .HasColumnName("hash_sha256")
            .HasMaxLength(64)
            .IsRequired();

        builder.Property(historial => historial.Estado)
            .HasColumnName("estado")
            .ComoCodigoEnum()
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(historial => historial.Observacion)
            .HasColumnName("observacion")
            .HasMaxLength(1000);

        builder.Property(historial => historial.FechaCreacion)
            .HasColumnName("fecha_registro")
            .HasColumnType("timestamptz")
            .IsRequired();

        builder.Property(historial => historial.UsuarioAutorId)
            .HasColumnName("usuario_actor_id")
            .HasColumnType("uuid")
            .IsRequired();

        builder.Property(historial => historial.CorrelacionId)
            .HasColumnName("correlacion_id")
            .HasColumnType("uuid")
            .IsRequired();

        builder.HasIndex(historial => new { historial.DocumentoPostulacionId, historial.NumeroVersion })
            .IsUnique()
            .HasDatabaseName(TraductorExcepcionesPersistencia.IndiceHistorialDocumentoVersionUnica);
    }
}
