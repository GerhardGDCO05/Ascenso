using Ascenso.Auditoria.Domain.Consentimientos.Agregados;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Configuraciones;

/// <summary>
/// Mapea <see cref="ConsentimientoDatosBecario"/> a <c>audit.consentimiento_datos_becario</c>.
/// Solo puede haber un consentimiento vigente por beca y donante.
/// </summary>
public sealed class ConsentimientoDatosBecarioConfiguracion : IEntityTypeConfiguration<ConsentimientoDatosBecario>
{
    public void Configure(EntityTypeBuilder<ConsentimientoDatosBecario> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("consentimiento_datos_becario");
        builder.HasKey(c => c.Id);
        builder.Ignore(c => c.EventosDominio);
        builder.Ignore(c => c.EstaVigente);

        builder.Property(c => c.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(c => c.PostulanteEstudianteId).HasColumnName("postulante_estudiante_id").IsRequired();
        builder.Property(c => c.BecaId).HasColumnName("beca_id").IsRequired();
        builder.Property(c => c.DonanteId).HasColumnName("donante_id").IsRequired();
        builder.Property(c => c.PermiteDatosIndividuales).HasColumnName("permite_datos_individuales").IsRequired();
        builder.Property(c => c.AlcanceConsentimiento)
            .HasColumnName("alcance_consentimiento")
            .HasMaxLength(ConsentimientoDatosBecario.LongitudMaximaAlcance)
            .IsRequired();
        builder.Property(c => c.FechaConsentimiento).HasColumnName("fecha_consentimiento").IsRequired();
        builder.Property(c => c.Revocado).HasColumnName("revocado").IsRequired();
        builder.Property(c => c.FechaRevocacion).HasColumnName("fecha_revocacion");
        builder.Property(c => c.FechaCreacion).HasColumnName("fecha_creacion").IsRequired();
        builder.Property(c => c.UsuarioCreacionId).HasColumnName("usuario_creacion_id").IsRequired();
        builder.Property(c => c.FechaUltimaModificacion).HasColumnName("fecha_ultima_modificacion").IsRequired();
        builder.Property(c => c.UsuarioModificacionId).HasColumnName("usuario_modificacion_id").IsRequired();
        builder.Property(c => c.Version).HasColumnName("version").IsConcurrencyToken().IsRequired();

        builder.HasIndex(c => new { c.BecaId, c.DonanteId })
            .IsUnique()
            .HasFilter("revocado = false")
            .HasDatabaseName("ux_consentimiento_vigente_beca_donante");
        builder.HasIndex(c => c.PostulanteEstudianteId).HasDatabaseName("ix_consentimiento_postulante");
        builder.HasIndex(c => c.DonanteId).HasDatabaseName("ix_consentimiento_donante");

        builder.ToTable(tabla => tabla.HasCheckConstraint(
            "ck_consentimiento_revocacion_coherente",
            "(revocado = false AND fecha_revocacion IS NULL) OR (revocado = true AND fecha_revocacion IS NOT NULL)"));
    }
}
