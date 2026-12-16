using Ascenso.Plataforma.Domain.Identidad.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ascenso.Plataforma.Infrastructure.Persistence.Configuraciones;

internal sealed class PersonaConfiguracion : IEntityTypeConfiguration<Persona>
{
    public void Configure(EntityTypeBuilder<Persona> builder)
    {
        builder.ToTable("personas", PlataformaDbContext.Esquema);

        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(p => p.Nombres)
            .HasColumnName("nombres")
            .HasMaxLength(Persona.LongitudMaximaNombres)
            .IsRequired();

        builder.Property(p => p.Apellidos)
            .HasColumnName("apellidos")
            .HasMaxLength(Persona.LongitudMaximaApellidos)
            .IsRequired();

        builder.Property(p => p.Email)
            .HasColumnName("email")
            .HasMaxLength(Persona.LongitudMaximaEmail)
            .IsRequired();

        builder.Property(p => p.TipoDocumento)
            .HasColumnName("tipo_documento")
            .HasMaxLength(Persona.LongitudMaximaTipoDocumento);

        builder.Property(p => p.NumeroDocumento)
            .HasColumnName("numero_documento")
            .HasMaxLength(Persona.LongitudMaximaNumeroDocumento);

        builder.Property(p => p.Telefono)
            .HasColumnName("telefono")
            .HasMaxLength(Persona.LongitudMaximaTelefono);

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
    }
}
