using Ascenso.Auditoria.Domain.Auditoria.Agregados;
using Ascenso.Auditoria.Domain.Auditoria.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Ascenso.Auditoria.Infrastructure.Persistence.Configuraciones;

/// <summary>
/// Mapea <see cref="RegistroAuditoria"/> a <c>audit.registro_auditoria</c>.
/// Las propiedades no tienen setter: EF Core las lee y escribe por sus campos internos.
/// </summary>
public sealed class RegistroAuditoriaConfiguracion : IEntityTypeConfiguration<RegistroAuditoria>
{
    private static readonly Dictionary<TipoAccionAuditoria, string> _codigosTipoAccion = new()
    {
        [TipoAccionAuditoria.Aprobacion] = "APROBACION",
        [TipoAccionAuditoria.Rechazo] = "RECHAZO",
        [TipoAccionAuditoria.Otorgamiento] = "OTORGAMIENTO",
        [TipoAccionAuditoria.Activacion] = "ACTIVACION",
        [TipoAccionAuditoria.Suspension] = "SUSPENSION",
        [TipoAccionAuditoria.Reanudacion] = "REANUDACION",
        [TipoAccionAuditoria.Revocacion] = "REVOCACION",
        [TipoAccionAuditoria.Renovacion] = "RENOVACION",
        [TipoAccionAuditoria.CierreOferta] = "CIERRE_OFERTA"
    };

    public void Configure(EntityTypeBuilder<RegistroAuditoria> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("registro_auditoria");
        builder.HasKey(r => r.Id);

        builder.Property(r => r.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(r => r.Secuencia).HasColumnName("secuencia").IsRequired();
        builder.Property(r => r.FechaCreacion).HasColumnName("fecha_creacion").IsRequired();
        builder.Property(r => r.UsuarioAutorId).HasColumnName("usuario_autor_id").IsRequired();
        builder.Property(r => r.CorrelacionId).HasColumnName("correlacion_id").IsRequired();
        builder.Property(r => r.EventoOrigenId).HasColumnName("evento_origen_id").IsRequired();
        builder.Property(r => r.MicroservicioOrigen).HasColumnName("microservicio_origen").HasMaxLength(40).IsRequired();
        builder.Property(r => r.FechaHoraExacta).HasColumnName("fecha_hora_exacta").IsRequired();
        builder.Property(r => r.RolAutor).HasColumnName("rol_autor").HasMaxLength(60).IsRequired();
        builder.Property(r => r.NombreAutor).HasColumnName("nombre_autor").HasMaxLength(200).IsRequired();
        builder.Property(r => r.TipoAccion)
            .HasColumnName("tipo_accion")
            .HasMaxLength(30)
            .HasConversion(new ValueConverter<TipoAccionAuditoria, string>(
                valor => _codigosTipoAccion[valor],
                codigo => _codigosTipoAccion.Single(par => par.Value == codigo).Key))
            .IsRequired();
        builder.Property(r => r.EntidadAfectada).HasColumnName("entidad_afectada").HasMaxLength(80).IsRequired();
        builder.Property(r => r.IdEntidadAfectada).HasColumnName("id_entidad_afectada").IsRequired();
        builder.Property(r => r.EstadoAnterior).HasColumnName("estado_anterior").HasMaxLength(60);
        builder.Property(r => r.EstadoNuevo).HasColumnName("estado_nuevo").HasMaxLength(60).IsRequired();
        builder.Property(r => r.MotivoJustificado).HasColumnName("motivo_justificado").HasMaxLength(2000).IsRequired();
        builder.Property(r => r.PostulanteEstudianteId).HasColumnName("postulante_estudiante_id");
        builder.Property(r => r.BecaId).HasColumnName("beca_id");
        builder.Property(r => r.ProgramaBecaId).HasColumnName("programa_beca_id");
        builder.Property(r => r.OperacionCriticaConOtp).HasColumnName("operacion_critica_con_otp").IsRequired();
        builder.Property(r => r.HashAnterior).HasColumnName("hash_anterior").HasMaxLength(64).IsFixedLength().IsRequired();
        builder.Property(r => r.HashRegistro).HasColumnName("hash_registro").HasMaxLength(64).IsFixedLength().IsRequired();

        builder.HasIndex(r => r.Secuencia).IsUnique().HasDatabaseName("ux_registro_auditoria_secuencia");
        builder.HasIndex(r => r.EventoOrigenId).IsUnique().HasDatabaseName("ux_registro_auditoria_evento_origen");
        builder.HasIndex(r => r.BecaId).HasDatabaseName("ix_registro_auditoria_beca");
        builder.HasIndex(r => r.PostulanteEstudianteId).HasDatabaseName("ix_registro_auditoria_postulante");
        builder.HasIndex(r => r.ProgramaBecaId).HasDatabaseName("ix_registro_auditoria_programa");
        builder.HasIndex(r => r.UsuarioAutorId).HasDatabaseName("ix_registro_auditoria_usuario_autor");
        builder.HasIndex(r => r.FechaHoraExacta).HasDatabaseName("ix_registro_auditoria_fecha_hora");

        builder.ToTable(tabla =>
        {
            tabla.HasCheckConstraint("ck_registro_auditoria_secuencia_positiva", "secuencia >= 1");
            tabla.HasCheckConstraint("ck_registro_auditoria_motivo_no_vacio", "length(btrim(motivo_justificado)) > 0");
        });
    }
}
