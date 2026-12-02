using Ascenso.Postulaciones.Domain.Asignaciones.Agregados;
using Ascenso.Postulaciones.Domain.ConflictosInteres.Agregados;
using Ascenso.Postulaciones.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ascenso.Postulaciones.Infrastructure.Persistence.Configuraciones;

/// <summary>
/// Configuración de persistencia EF Core para el agregado <see cref="ConflictoInteres"/>.
/// </summary>
internal sealed class ConflictoInteresConfiguracion : IEntityTypeConfiguration<ConflictoInteres>
{
    public void Configure(EntityTypeBuilder<ConflictoInteres> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var rolesSql = ConfiguracionPersistencia.ValoresSql<RolConflicto>();
        var estadosSql = ConfiguracionPersistencia.ValoresSql<EstadoSeguimientoConflictoInteres>();
        var tiposDelegadoSql = ConfiguracionPersistencia.ValoresSql<TipoDelegado>();

        builder.ToTable("conflictos_interes", tabla =>
        {
            tabla.HasCheckConstraint(
                "ck_conflictos_interes_irreversible",
                "irreversible = true");
            tabla.HasCheckConstraint(
                "ck_conflictos_interes_rol",
                $"rol_declarante IN ({rolesSql})");
            tabla.HasCheckConstraint(
                "ck_conflictos_interes_estado",
                $"estado_seguimiento IN ({estadosSql})");
            tabla.HasCheckConstraint(
                "ck_conflictos_interes_motivo",
                $"length(btrim(motivo_justificado)) >= {ConflictoInteres.LongitudMinimaMotivo}");
            tabla.HasCheckConstraint(
                "ck_conflictos_interes_tipo_delegado",
                $"tipo_delegado IS NULL OR tipo_delegado IN ({tiposDelegadoSql})");
            tabla.HasCheckConstraint(
                "ck_conflictos_interes_coherencia",
                $"(rol_declarante = 'EVALUADOR' AND asignacion_reasignada_id IS NOT NULL AND estado_seguimiento IN ('REEMPLAZADO', 'REEMPLAZO_PENDIENTE') AND tipo_delegado IS NULL AND usuario_reemplazo_delegado_id IS NULL AND fecha_delegacion IS NULL AND delegado_por_usuario_id IS NULL AND ((estado_seguimiento = 'REEMPLAZADO' AND asignacion_reemplazo_id IS NOT NULL AND asignacion_reemplazo_id <> asignacion_reasignada_id) OR (estado_seguimiento = 'REEMPLAZO_PENDIENTE' AND asignacion_reemplazo_id IS NULL))) OR (rol_declarante = 'COORDINADOR' AND asignacion_reasignada_id IS NULL AND asignacion_reemplazo_id IS NULL AND ((estado_seguimiento = 'DELEGACION_PENDIENTE' AND tipo_delegado IS NULL AND usuario_reemplazo_delegado_id IS NULL AND fecha_delegacion IS NULL AND delegado_por_usuario_id IS NULL) OR (estado_seguimiento = 'DELEGADO' AND tipo_delegado IS NOT NULL AND usuario_reemplazo_delegado_id IS NOT NULL AND fecha_delegacion IS NOT NULL AND delegado_por_usuario_id IS NOT NULL))) OR rol_declarante NOT IN ({rolesSql}) OR estado_seguimiento NOT IN ({estadosSql}) OR (tipo_delegado IS NOT NULL AND tipo_delegado NOT IN ({tiposDelegadoSql}))");
        });

        builder.HasKey(conflicto => conflicto.Id)
            .HasName("pk_conflictos_interes");

        builder.Ignore(conflicto => conflicto.EventosDominio);

        ConfiguracionPersistencia.ConfigurarEntidadAuditable(builder);

        builder.Property(conflicto => conflicto.PostulacionId)
            .HasColumnName("postulacion_id")
            .HasColumnType("uuid")
            .IsRequired();

        builder.Property(conflicto => conflicto.ConvocatoriaId)
            .HasColumnName("convocatoria_id")
            .HasColumnType("uuid")
            .IsRequired();

        builder.Property(conflicto => conflicto.UsuarioDeclaranteId)
            .HasColumnName("usuario_declarante_id")
            .HasColumnType("uuid")
            .IsRequired();

        builder.Property(conflicto => conflicto.RolDeclarante)
            .HasColumnName("rol_declarante")
            .ComoCodigoEnum()
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(conflicto => conflicto.MotivoJustificado)
            .HasColumnName("motivo_justificado")
            .HasMaxLength(ConflictoInteres.LongitudMaximaMotivo)
            .IsRequired();

        builder.Property(conflicto => conflicto.FechaDeclaracion)
            .HasColumnName("fecha_declaracion")
            .HasColumnType("timestamptz")
            .IsRequired();

        builder.Property(conflicto => conflicto.IpOrigen)
            .HasColumnName("ip_origen")
            .HasMaxLength(ConflictoInteres.LongitudMaximaIpOrigen);

        builder.Property(conflicto => conflicto.Irreversible)
            .HasColumnName("irreversible")
            .HasColumnType("boolean")
            .HasDefaultValue(true)
            .IsRequired();

        builder.Property(conflicto => conflicto.EstadoSeguimiento)
            .HasColumnName("estado_seguimiento")
            .ComoCodigoEnum()
            .HasMaxLength(30)
            .IsRequired();

        builder.Property(conflicto => conflicto.AsignacionReasignadaId)
            .HasColumnName("asignacion_reasignada_id")
            .HasColumnType("uuid");

        builder.Property(conflicto => conflicto.AsignacionReemplazoId)
            .HasColumnName("asignacion_reemplazo_id")
            .HasColumnType("uuid");

        builder.Property(conflicto => conflicto.UsuarioReemplazoDelegadoId)
            .HasColumnName("usuario_reemplazo_delegado_id")
            .HasColumnType("uuid");

        builder.Property(conflicto => conflicto.TipoDelegado)
            .HasColumnName("tipo_delegado")
            .ComoCodigoEnumOpcional()
            .HasMaxLength(20);

        builder.Property(conflicto => conflicto.FechaDelegacion)
            .HasColumnName("fecha_delegacion")
            .HasColumnType("timestamptz");

        builder.Property(conflicto => conflicto.DelegadoPorUsuarioId)
            .HasColumnName("delegado_por_usuario_id")
            .HasColumnType("uuid");

        builder.HasOne<AsignacionEvaluacion>()
            .WithMany()
            .HasForeignKey(conflicto => conflicto.AsignacionReasignadaId)
            .HasConstraintName("fk_conflictos_interes_asignacion_reasignada")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<AsignacionEvaluacion>()
            .WithMany()
            .HasForeignKey(conflicto => conflicto.AsignacionReemplazoId)
            .HasConstraintName("fk_conflictos_interes_asignacion_reemplazo")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(conflicto => new
        {
            conflicto.UsuarioDeclaranteId,
            conflicto.PostulacionId
        })
            .IsUnique()
            .HasDatabaseName(TraductorExcepcionesPersistencia.IndiceConflictoInteresDeclarantePostulacionUnico);

        builder.HasIndex(conflicto => conflicto.PostulacionId)
            .HasDatabaseName("ix_conflictos_interes_postulacion");

        builder.HasIndex(conflicto => new
        {
            conflicto.ConvocatoriaId,
            conflicto.EstadoSeguimiento,
            conflicto.FechaDeclaracion
        })
            .HasDatabaseName("ix_conflictos_interes_convocatoria_estado");
    }
}
