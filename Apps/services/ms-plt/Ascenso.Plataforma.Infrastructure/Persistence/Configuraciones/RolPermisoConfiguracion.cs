using Ascenso.Plataforma.Domain.Rbac.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ascenso.Plataforma.Infrastructure.Persistence.Configuraciones;

internal sealed class RolPermisoConfiguracion : IEntityTypeConfiguration<RolPermiso>
{
    public void Configure(EntityTypeBuilder<RolPermiso> builder)
    {
        builder.ToTable("roles_permisos", PlataformaDbContext.Esquema);

        builder.HasKey(rp => new { rp.RolId, rp.PermisoId });

        builder.Property(rp => rp.RolId)
            .HasColumnName("rol_id")
            .IsRequired();

        builder.Property(rp => rp.PermisoId)
            .HasColumnName("permiso_id")
            .IsRequired();

        builder.Property(rp => rp.CodigoPermiso)
            .HasColumnName("codigo_permiso")
            .HasMaxLength(Permiso.LongitudMaximaCodigo)
            .IsRequired();

        builder.Property(rp => rp.FechaAsignacionUtc)
            .HasColumnName("fecha_asignacion_utc")
            .IsRequired();

        builder.HasOne<Permiso>()
            .WithMany()
            .HasForeignKey(rp => rp.PermisoId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
