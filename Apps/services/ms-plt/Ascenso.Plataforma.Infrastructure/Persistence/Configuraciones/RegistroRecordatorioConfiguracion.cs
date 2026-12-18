using Ascenso.Plataforma.Domain.Comunicaciones.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ascenso.Plataforma.Infrastructure.Persistence.Configuraciones;

internal sealed class RegistroRecordatorioConfiguracion : IEntityTypeConfiguration<RegistroRecordatorio>
{
    public void Configure(EntityTypeBuilder<RegistroRecordatorio> builder)
    {
        builder.ToTable("registros_recordatorio", PlataformaDbContext.Esquema);

        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(r => r.TipoPlazo)
            .HasColumnName("tipo_plazo")
            .HasMaxLength(40)
            .HasConversion(
                valor => ConfiguracionRecordatorioConfiguracion.FormatearTipoPlazo(valor),
                texto => ConfiguracionRecordatorioConfiguracion.ParsearTipoPlazo(texto))
            .IsRequired();

        builder.Property(r => r.ReferenciaId)
            .HasColumnName("referencia_id")
            .IsRequired();

        builder.Property(r => r.UsuarioDestinatarioId)
            .HasColumnName("usuario_destinatario_id")
            .IsRequired();

        builder.Property(r => r.DiasAnticipacion)
            .HasColumnName("dias_anticipacion")
            .IsRequired();

        builder.Property(r => r.NotificacionId)
            .HasColumnName("notificacion_id")
            .IsRequired();

        builder.Property(r => r.FechaCreacion)
            .HasColumnName("fecha_creacion")
            .IsRequired();

        builder.Property(r => r.UsuarioAutorId)
            .HasColumnName("usuario_autor_id")
            .IsRequired();

        builder.Property(r => r.CorrelacionId)
            .HasColumnName("correlacion_id")
            .IsRequired();

        builder.HasIndex(r => new { r.TipoPlazo, r.ReferenciaId, r.UsuarioDestinatarioId, r.DiasAnticipacion })
            .IsUnique()
            .HasDatabaseName("ux_registros_recordatorio_clave");
    }
}
