using Ascenso.Auditoria.Domain.Indicadores.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Configuraciones;

/// <summary>
/// Mapea <see cref="EstadoPostulacionIndicador"/> a <c>audit.estado_postulacion_indicador</c> (RF-40).
/// </summary>
public sealed class EstadoPostulacionIndicadorConfiguracion : IEntityTypeConfiguration<EstadoPostulacionIndicador>
{
    public void Configure(EntityTypeBuilder<EstadoPostulacionIndicador> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("estado_postulacion_indicador");
        builder.HasKey(e => e.ClavePostulacion);

        builder.Property(e => e.ClavePostulacion)
            .HasColumnName("clave_postulacion")
            .ValueGeneratedNever();
        builder.Property(e => e.ProgramaBecaId)
            .HasColumnName("programa_beca_id")
            .IsRequired();
        builder.Property(e => e.PeriodoAcademicoId)
            .HasColumnName("periodo_academico_id")
            .IsRequired();
        builder.Property(e => e.PostulanteEstudianteId)
            .HasColumnName("postulante_estudiante_id")
            .IsRequired();
        builder.Property(e => e.EstadoActual)
            .HasColumnName("estado_actual")
            .HasMaxLength(EstadoPostulacionIndicador.LongitudMaximaEstado)
            .IsRequired();
        builder.Property(e => e.Activa)
            .HasColumnName("activa")
            .IsRequired();
        builder.Property(e => e.FechaUltimoEventoUtc)
            .HasColumnName("fecha_ultimo_evento_utc")
            .IsRequired();

        builder.HasIndex(e => new { e.ProgramaBecaId, e.PeriodoAcademicoId, e.PostulanteEstudianteId })
            .HasDatabaseName("ix_estado_postulacion_indicador_programa_periodo_postulante");
    }
}
