using Ascenso.Auditoria.Domain.Historial.Agregados;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Configuraciones;

/// <summary>
/// Mapea <see cref="EventoHistorialBecario"/> a <c>audit.evento_historial_becario</c>.
/// </summary>
public sealed class EventoHistorialBecarioConfiguracion : IEntityTypeConfiguration<EventoHistorialBecario>
{
    public void Configure(EntityTypeBuilder<EventoHistorialBecario> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("evento_historial_becario");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(e => e.FechaCreacion).HasColumnName("fecha_recepcion").IsRequired();
        builder.Property(e => e.UsuarioAutorId).HasColumnName("usuario_autor_id").IsRequired();
        builder.Property(e => e.CorrelacionId).HasColumnName("correlacion_id").IsRequired();
        builder.Property(e => e.EventoOrigenId).HasColumnName("evento_origen_id").IsRequired();
        builder.Property(e => e.HistorialId).HasColumnName("historial_id").IsRequired();
        builder.Property(e => e.FechaHecho).HasColumnName("fecha_hecho").IsRequired();
        builder.Property(e => e.PostulanteEstudianteId).HasColumnName("postulante_estudiante_id").IsRequired();
        builder.Property(e => e.CadenaBecaId).HasColumnName("cadena_beca_id").IsRequired();
        builder.Property(e => e.BecaId).HasColumnName("beca_id").IsRequired();
        builder.Property(e => e.ProgramaBecaId).HasColumnName("programa_beca_id").IsRequired();
        builder.Property(e => e.PeriodoAcademicoId).HasColumnName("periodo_academico_id").IsRequired();
        builder.Property(e => e.TipoEntidad).HasColumnName("tipo_entidad").HasMaxLength(EventoHistorialBecario.LongitudMaximaCodigo).IsRequired();
        builder.Property(e => e.EntidadReferenciaId).HasColumnName("entidad_referencia_id").IsRequired();
        builder.Property(e => e.EstadoAnterior).HasColumnName("estado_anterior").HasMaxLength(EventoHistorialBecario.LongitudMaximaCodigo);
        builder.Property(e => e.EstadoNuevo).HasColumnName("estado_nuevo").HasMaxLength(EventoHistorialBecario.LongitudMaximaCodigo).IsRequired();
        builder.Property(e => e.MotivoJustificado).HasColumnName("motivo_justificado").HasMaxLength(EventoHistorialBecario.LongitudMaximaMotivo).IsRequired();
        builder.Property(e => e.TieneJustificacionDetallada).HasColumnName("tiene_justificacion_detallada").IsRequired();
        builder.Property(e => e.AutorizacionOtpId).HasColumnName("autorizacion_otp_id");
        builder.Property(e => e.EstadoTerminalIrreversible).HasColumnName("estado_terminal_irreversible").IsRequired();

        builder.HasIndex(e => e.EventoOrigenId).IsUnique().HasDatabaseName("ux_evento_historial_becario_evento_origen");
        builder.HasIndex(e => new { e.PostulanteEstudianteId, e.FechaHecho }).HasDatabaseName("ix_evento_historial_becario_postulante_fecha");
        builder.HasIndex(e => e.BecaId).HasDatabaseName("ix_evento_historial_becario_beca");
        builder.HasIndex(e => e.CadenaBecaId).HasDatabaseName("ix_evento_historial_becario_cadena");
        builder.HasIndex(e => new { e.ProgramaBecaId, e.PeriodoAcademicoId }).HasDatabaseName("ix_evento_historial_becario_programa_periodo");
    }
}
