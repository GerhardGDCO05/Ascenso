using Ascenso.Auditoria.Domain.Indicadores.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Configuraciones;

/// <summary>
/// Mapea <see cref="EstadoBecaIndicador"/> a <c>audit.estado_beca_indicador</c> (RF-40).
/// </summary>
public sealed class EstadoBecaIndicadorConfiguracion : IEntityTypeConfiguration<EstadoBecaIndicador>
{
    public void Configure(EntityTypeBuilder<EstadoBecaIndicador> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("estado_beca_indicador");
        builder.HasKey(e => e.BecaId);

        builder.Property(e => e.BecaId)
            .HasColumnName("beca_id")
            .ValueGeneratedNever();
        builder.Property(e => e.ProgramaBecaId)
            .HasColumnName("programa_beca_id")
            .IsRequired();
        builder.Property(e => e.PeriodoAcademicoId)
            .HasColumnName("periodo_academico_id")
            .IsRequired();
        builder.Property(e => e.PostulanteEstudianteId)
            .HasColumnName("postulante_estudiante_id");
        builder.Property(e => e.EstadoBeca)
            .HasColumnName("estado_beca")
            .HasMaxLength(EstadoBecaIndicador.LongitudMaximaEstado)
            .IsRequired();
        builder.Property(e => e.FueActivada)
            .HasColumnName("fue_activada")
            .IsRequired();
        builder.Property(e => e.EnRiesgoIncumplimiento)
            .HasColumnName("en_riesgo_incumplimiento")
            .IsRequired();
        builder.Property(e => e.UltimoMotivoRiesgo)
            .HasColumnName("ultimo_motivo_riesgo")
            .HasMaxLength(EstadoBecaIndicador.LongitudMaximaMotivoRiesgo);
        builder.Property(e => e.FechaUltimoEstadoBecaUtc)
            .HasColumnName("fecha_ultimo_estado_beca_utc");
        builder.Property(e => e.FechaUltimaSenialRiesgoUtc)
            .HasColumnName("fecha_ultima_senial_riesgo_utc");

        builder.HasIndex(e => new { e.ProgramaBecaId, e.PeriodoAcademicoId })
            .HasDatabaseName("ix_estado_beca_indicador_programa_periodo");
    }
}
