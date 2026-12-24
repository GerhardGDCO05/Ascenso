using Ascenso.Plataforma.Domain.Comunicaciones.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ascenso.Plataforma.Infrastructure.Persistence.Configuraciones;

internal sealed class EventoIntegracionProcesadoConfiguracion : IEntityTypeConfiguration<EventoIntegracionProcesado>
{
    public const string IndiceCorrelacionBeca = "ix_eventos_integracion_procesados_correlacion_beca";
    public const string IndiceUnicoClaveCorrelacion = "ux_eventos_integracion_procesados_correlacion";

    public void Configure(EntityTypeBuilder<EventoIntegracionProcesado> builder)
    {
        builder.ToTable("eventos_integracion_procesados", PlataformaDbContext.Esquema);

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id)
            .HasColumnName("event_id")
            .ValueGeneratedNever();

        builder.Ignore(e => e.EventId);

        builder.Property(e => e.TipoEvento)
            .HasColumnName("tipo_evento")
            .HasMaxLength(EventoIntegracionProcesado.LongitudMaximaTipoEvento)
            .IsRequired();

        builder.Property(e => e.CorrelacionId)
            .HasColumnName("correlation_id")
            .IsRequired();

        builder.Property(e => e.BecaId)
            .HasColumnName("beca_id");

        builder.Property(e => e.ClaveDeduplicacionCorrelacion)
            .HasColumnName("clave_deduplicacion_correlacion")
            .HasMaxLength(EventoIntegracionProcesado.LongitudMaximaClaveCorrelacion);

        builder.Property(e => e.FechaCreacion)
            .HasColumnName("fecha_procesamiento_utc")
            .IsRequired();

        builder.Property(e => e.UsuarioAutorId)
            .HasColumnName("usuario_autor_id")
            .IsRequired();

        builder.HasIndex(e => new { e.CorrelacionId, e.BecaId })
            .HasDatabaseName(IndiceCorrelacionBeca);

        builder.HasIndex(e => e.ClaveDeduplicacionCorrelacion)
            .IsUnique()
            .HasFilter("clave_deduplicacion_correlacion IS NOT NULL")
            .HasDatabaseName(IndiceUnicoClaveCorrelacion);
    }
}
