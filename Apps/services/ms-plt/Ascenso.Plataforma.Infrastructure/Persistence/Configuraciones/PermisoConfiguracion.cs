using Ascenso.Plataforma.Domain.Rbac.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ascenso.Plataforma.Infrastructure.Persistence.Configuraciones;

internal sealed class PermisoConfiguracion : IEntityTypeConfiguration<Permiso>
{
    public void Configure(EntityTypeBuilder<Permiso> builder)
    {
        builder.ToTable("permisos", PlataformaDbContext.Esquema);

        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(p => p.Codigo)
            .HasColumnName("codigo")
            .HasMaxLength(Permiso.LongitudMaximaCodigo)
            .IsRequired();

        builder.Property(p => p.Nombre)
            .HasColumnName("nombre")
            .HasMaxLength(Permiso.LongitudMaximaNombre)
            .IsRequired();

        builder.Property(p => p.Descripcion)
            .HasColumnName("descripcion")
            .HasMaxLength(Permiso.LongitudMaximaDescripcion)
            .IsRequired();

        builder.Property(p => p.Modulo)
            .HasColumnName("modulo")
            .HasMaxLength(Permiso.LongitudMaximaModulo)
            .IsRequired();

        builder.Property(p => p.EsSensible)
            .HasColumnName("es_sensible")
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

        builder.HasIndex(p => p.Codigo)
            .IsUnique()
            .HasDatabaseName("ux_permisos_codigo");
    }
}
