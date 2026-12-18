using Ascenso.Plataforma.Domain.Comunicaciones.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ascenso.Plataforma.Infrastructure.Persistence.Configuraciones;

internal sealed class PlazoVigiladoConfiguracion : IEntityTypeConfiguration<PlazoVigilado>
{
    public void Configure(EntityTypeBuilder<PlazoVigilado> builder)
    {
        builder.ToTable("plazos_vigilados", PlataformaDbContext.Esquema);

        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(p => p.TipoPlazo)
            .HasColumnName("tipo_plazo")
            .HasMaxLength(40)
            .HasConversion(
                valor => ConfiguracionRecordatorioConfiguracion.FormatearTipoPlazo(valor),
                texto => ConfiguracionRecordatorioConfiguracion.ParsearTipoPlazo(texto))
            .IsRequired();

        builder.Property(p => p.ReferenciaId)
            .HasColumnName("referencia_id")
            .IsRequired();

        builder.Property(p => p.UsuarioDestinatarioId)
            .HasColumnName("usuario_destinatario_id")
            .IsRequired();

        builder.Property(p => p.ProgramaBecaId)
            .HasColumnName("programa_beca_id")
            .IsRequired();

        builder.Property(p => p.ConvocatoriaId)
            .HasColumnName("convocatoria_id")
            .IsRequired();

        builder.Property(p => p.CodigoExpediente)
            .HasColumnName("codigo_expediente")
            .HasMaxLength(PlazoVigilado.LongitudMaximaCodigoExpediente)
            .IsRequired();

        builder.Property(p => p.NombrePrograma)
            .HasColumnName("nombre_programa")
            .HasMaxLength(PlazoVigilado.LongitudMaximaNombrePrograma)
            .IsRequired();

        builder.Property(p => p.FechaLimite)
            .HasColumnName("fecha_limite")
            .HasColumnType("date")
            .IsRequired();

        builder.Property(p => p.Cumplido)
            .HasColumnName("cumplido")
            .IsRequired();

        builder.Property(p => p.FechaCumplimiento)
            .HasColumnName("fecha_cumplimiento");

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

        builder.HasIndex(p => new { p.TipoPlazo, p.ReferenciaId, p.UsuarioDestinatarioId })
            .IsUnique()
            .HasDatabaseName("ux_plazos_vigilados_clave");

        builder.HasIndex(p => new { p.TipoPlazo, p.Cumplido, p.FechaLimite })
            .HasDatabaseName("ix_plazos_vigilados_pendientes");
    }
}
