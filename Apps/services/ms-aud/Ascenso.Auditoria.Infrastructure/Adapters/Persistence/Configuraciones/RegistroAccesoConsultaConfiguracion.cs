using Ascenso.Auditoria.Domain.Historial.Agregados;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Configuraciones;

/// <summary>
/// Mapea <see cref="RegistroAccesoConsulta"/> a <c>audit.registro_acceso_consulta</c>.
/// </summary>
public sealed class RegistroAccesoConsultaConfiguracion : IEntityTypeConfiguration<RegistroAccesoConsulta>
{
    public void Configure(EntityTypeBuilder<RegistroAccesoConsulta> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("registro_acceso_consulta");
        builder.HasKey(r => r.Id);

        builder.Property(r => r.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(r => r.FechaCreacion).HasColumnName("fecha_consulta").IsRequired();
        builder.Property(r => r.UsuarioAutorId).HasColumnName("consultor_id").IsRequired();
        builder.Property(r => r.CorrelacionId).HasColumnName("correlacion_id").IsRequired();
        builder.Property(r => r.Recurso).HasColumnName("recurso").HasMaxLength(40).IsRequired();
        builder.Property(r => r.RolesConsultor).HasColumnName("roles_consultor").HasMaxLength(RegistroAccesoConsulta.LongitudMaximaRoles).IsRequired();
        builder.Property(r => r.PostulanteConsultadoId).HasColumnName("postulante_consultado_id");
        builder.Property(r => r.Filtros).HasColumnName("filtros").HasMaxLength(RegistroAccesoConsulta.LongitudMaximaFiltros).IsRequired();

        builder.HasIndex(r => r.UsuarioAutorId).HasDatabaseName("ix_registro_acceso_consulta_consultor");
        builder.HasIndex(r => r.PostulanteConsultadoId).HasDatabaseName("ix_registro_acceso_consulta_postulante");
        builder.HasIndex(r => r.FechaCreacion).HasDatabaseName("ix_registro_acceso_consulta_fecha");
    }
}
