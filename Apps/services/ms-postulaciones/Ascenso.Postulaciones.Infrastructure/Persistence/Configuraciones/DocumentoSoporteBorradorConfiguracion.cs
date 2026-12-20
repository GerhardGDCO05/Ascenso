using Ascenso.Postulaciones.Domain.Borradores.Entidades;
using Ascenso.Postulaciones.Domain.Borradores.Servicios;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ascenso.Postulaciones.Infrastructure.Persistence.Configuraciones;

/// <summary>
/// Configuración de persistencia EF Core para la entidad hija <see cref="DocumentoSoporteBorrador"/>.
/// </summary>
internal sealed class DocumentoSoporteBorradorConfiguracion : IEntityTypeConfiguration<DocumentoSoporteBorrador>
{
    public void Configure(EntityTypeBuilder<DocumentoSoporteBorrador> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("documentos_soporte_borrador", tabla =>
        {
            tabla.HasCheckConstraint(
                "ck_documentos_soporte_borrador_tamanio_valido",
                $"tamanio_bytes > 0 AND tamanio_bytes <= {ValidadorArchivoSoporte.TamanioMaximoPermitidoBytes}");
        });

        builder.HasKey(documento => documento.Id)
            .HasName("pk_documentos_soporte_borrador");

        ConfiguracionPersistencia.ConfigurarEntidadAuditable(builder);

        builder.Property(documento => documento.BorradorPostulacionId)
            .HasColumnName("borrador_postulacion_id")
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

        builder.HasIndex(documento => new { documento.BorradorPostulacionId, documento.DocumentoRequeridoId })
            .IsUnique()
            .HasDatabaseName(TraductorExcepcionesPersistencia.IndiceDocumentoSoporteBorradorUnico);
    }
}
