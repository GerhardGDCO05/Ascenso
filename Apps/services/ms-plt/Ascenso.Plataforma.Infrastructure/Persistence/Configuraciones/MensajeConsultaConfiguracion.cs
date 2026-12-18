using Ascenso.Plataforma.Domain.Mensajeria.Agregados;
using Ascenso.Plataforma.Domain.Mensajeria.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ascenso.Plataforma.Infrastructure.Persistence.Configuraciones;

internal sealed class MensajeConsultaConfiguracion : IEntityTypeConfiguration<MensajeConsulta>
{
    public void Configure(EntityTypeBuilder<MensajeConsulta> builder)
    {
        builder.ToTable("mensajes_consulta", PlataformaDbContext.Esquema);

        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(m => m.ConsultaId)
            .HasColumnName("consulta_id")
            .IsRequired();

        builder.Property(m => m.UsuarioRemitenteId)
            .HasColumnName("usuario_remitente_id")
            .IsRequired();

        builder.Property(m => m.RolRemitente)
            .HasColumnName("rol_remitente")
            .HasMaxLength(Consulta.LongitudMaximaRolRemitente)
            .IsRequired();

        builder.Property(m => m.Contenido)
            .HasColumnName("contenido")
            .HasMaxLength(4000)
            .IsRequired();

        builder.Property(m => m.Leido)
            .HasColumnName("leido")
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(m => m.FechaEnvio)
            .HasColumnName("fecha_envio")
            .IsRequired();

        builder.Property(m => m.FechaLectura)
            .HasColumnName("fecha_lectura");

        builder.HasIndex(m => new { m.ConsultaId, m.FechaEnvio, m.Id })
            .HasDatabaseName("ix_mensajes_consulta_consulta_fecha_id");
    }
}
