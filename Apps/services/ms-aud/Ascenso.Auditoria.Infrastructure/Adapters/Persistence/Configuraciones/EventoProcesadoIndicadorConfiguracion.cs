using Ascenso.Auditoria.Domain.Indicadores.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Configuraciones;

/// <summary>
/// Mapea <see cref="EventoProcesadoIndicador"/> a <c>audit.evento_procesado_indicador</c> (inbox <c>C8</c>).
/// </summary>
public sealed class EventoProcesadoIndicadorConfiguracion : IEntityTypeConfiguration<EventoProcesadoIndicador>
{
    public void Configure(EntityTypeBuilder<EventoProcesadoIndicador> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("evento_procesado_indicador");
        builder.HasKey(e => e.EventoOrigenId);

        builder.Property(e => e.EventoOrigenId)
            .HasColumnName("evento_origen_id")
            .ValueGeneratedNever();
        builder.Property(e => e.TipoEvento)
            .HasColumnName("tipo_evento")
            .HasMaxLength(EventoProcesadoIndicador.LongitudMaximaTipoEvento)
            .IsRequired();
        builder.Property(e => e.FechaProcesamientoUtc)
            .HasColumnName("fecha_procesamiento_utc")
            .IsRequired();
    }
}
