using Ascenso.Plataforma.Domain.Rbac.Agregados;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ascenso.Plataforma.Infrastructure.Persistence.Configuraciones;

internal sealed class RolConfiguracion : IEntityTypeConfiguration<Rol>
{
    public void Configure(EntityTypeBuilder<Rol> builder)
    {
        builder.ToTable("roles", PlataformaDbContext.Esquema);

        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(r => r.Codigo)
            .HasColumnName("codigo")
            .HasMaxLength(Rol.LongitudMaximaCodigo)
            .IsRequired();

        builder.Property(r => r.Nombre)
            .HasColumnName("nombre")
            .HasMaxLength(Rol.LongitudMaximaNombre)
            .IsRequired();

        builder.Property(r => r.NombreNormalizado)
            .HasColumnName("nombre_normalizado")
            .HasMaxLength(Rol.LongitudMaximaNombre)
            .IsRequired();

        builder.Property(r => r.Descripcion)
            .HasColumnName("descripcion")
            .HasMaxLength(Rol.LongitudMaximaDescripcion)
            .IsRequired();

        builder.Property(r => r.EsSistema)
            .HasColumnName("es_sistema")
            .IsRequired();

        builder.Property(r => r.Exige2FA)
            .HasColumnName("exige_2fa")
            .IsRequired();

        builder.Property(r => r.Activo)
            .HasColumnName("activo")
            .IsRequired();

        builder.Property(r => r.FechaCreacion)
            .HasColumnName("fecha_creacion")
            .IsRequired();

        builder.Property(r => r.UsuarioCreacionId)
            .HasColumnName("usuario_creacion_id")
            .IsRequired();

        builder.Property(r => r.FechaUltimaModificacion)
            .HasColumnName("fecha_ultima_modificacion")
            .IsRequired();

        builder.Property(r => r.UsuarioModificacionId)
            .HasColumnName("usuario_modificacion_id")
            .IsRequired();

        builder.Property(r => r.Version)
            .HasColumnName("version")
            .IsConcurrencyToken()
            .IsRequired();

        builder.Ignore(r => r.EventosDominio);

        builder.HasMany(r => r.Permisos)
            .WithOne()
            .HasForeignKey(rp => rp.RolId)
            .OnDelete(DeleteBehavior.Cascade);

        var navegacionPermisos = builder.Metadata.FindNavigation(nameof(Rol.Permisos));
        navegacionPermisos?.SetPropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(r => r.Codigo)
            .IsUnique()
            .HasDatabaseName("ux_roles_codigo");

        builder.HasIndex(r => r.NombreNormalizado)
            .IsUnique()
            .HasDatabaseName("ux_roles_nombre_normalizado");
    }
}
