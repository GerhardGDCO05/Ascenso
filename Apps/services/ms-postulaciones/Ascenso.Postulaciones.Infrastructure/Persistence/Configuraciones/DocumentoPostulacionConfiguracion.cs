using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Postulaciones.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ascenso.Postulaciones.Infrastructure.Persistence.Configuraciones;

/// <summary>
/// Configuración de persistencia EF Core para los documentos congelados de una postulación oficial.
/// </summary>
internal sealed class DocumentoPostulacionConfiguracion : IEntityTypeConfiguration<DocumentoPostulacion>
{
    public void Configure(EntityTypeBuilder<DocumentoPostulacion> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("documentos_postulacion", tabla =>
        {
            tabla.HasCheckConstraint(
                "ck_documentos_postulacion_estado_valido",
                $"estado IN ({ConfiguracionPersistencia.ValoresSql<EstadoDocumentoPostulacion>()})");
            tabla.HasCheckConstraint(
                "ck_documentos_postulacion_tamanio_valido",
                "tamanio_bytes > 0 AND tamanio_bytes <= 5242880");
        });

        builder.HasKey(documento => documento.Id)
            .HasName("pk_documentos_postulacion");

        ConfiguracionPersistencia.ConfigurarEntidadAuditable(builder);

        builder.Property(documento => documento.PostulacionId)
            .HasColumnName("postulacion_id")
            .HasColumnType("uuid")
            .IsRequired();

        builder.Property(documento => documento.DocumentoRequeridoId)
            .HasColumnName("documento_requerido_id")
            .HasColumnType("uuid")
            .IsRequired();

        builder.Property(documento => documento.NombreArchivoOriginal)
            .HasColumnName("nombre_archivo_original")
            .HasMaxLength(255)
            .IsRequired();

        builder.Property(documento => documento.TipoMime)
            .HasColumnName("tipo_mime")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(documento => documento.TamanioBytes)
            .HasColumnName("tamanio_bytes")
            .IsRequired();

        builder.Property(documento => documento.RutaAlmacenamiento)
            .HasColumnName("ruta_almacenamiento")
            .HasMaxLength(500)
            .IsRequired();

        builder.Property(documento => documento.HashSha256)
            .HasColumnName("hash_sha256")
            .HasMaxLength(64)
            .IsRequired();

        builder.Property(documento => documento.FechaCarga)
            .HasColumnName("fecha_carga")
            .HasColumnType("timestamptz")
            .IsRequired();

        builder.Property(documento => documento.Congelado)
            .HasColumnName("congelado")
            .IsRequired();

        builder.Property(documento => documento.Estado)
            .HasColumnName("estado")
            .ComoCodigoEnum()
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(documento => documento.VersionActual)
            .HasColumnName("version_actual")
            .IsRequired();

        builder.Property(documento => documento.MotivoRechazo)
            .HasColumnName("motivo_rechazo")
            .HasMaxLength(1000);

        builder.Property(documento => documento.FechaLimiteCorreccion)
            .HasColumnName("fecha_limite_correccion")
            .HasColumnType("timestamptz");

        builder.Property(documento => documento.UsuarioRevisorId)
            .HasColumnName("usuario_revisor_id")
            .HasColumnType("uuid");

        builder.Property(documento => documento.FechaRevision)
            .HasColumnName("fecha_revision")
            .HasColumnType("timestamptz");

        builder.HasMany(documento => documento.Historial)
            .WithOne()
            .HasForeignKey(historial => historial.DocumentoPostulacionId)
            .HasConstraintName("fk_historial_documentos_postulacion_documentos")
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(documento => documento.Historial)
            .HasField("_historial")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(documento => new { documento.PostulacionId, documento.DocumentoRequeridoId })
            .IsUnique()
            .HasDatabaseName(TraductorExcepcionesPersistencia.IndiceDocumentoPostulacionRequeridoUnico);
    }
}
