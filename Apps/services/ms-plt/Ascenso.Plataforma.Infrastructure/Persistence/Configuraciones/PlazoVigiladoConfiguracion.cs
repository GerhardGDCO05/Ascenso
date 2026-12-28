using Ascenso.Plataforma.Domain.Comunicaciones.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ascenso.Plataforma.Infrastructure.Persistence.Configuraciones;

internal sealed class PlazoVigiladoConfiguracion : IEntityTypeConfiguration<PlazoVigilado>
{
    public void Configure(EntityTypeBuilder<PlazoVigilado> builder)
    {
        builder.ToTable(
            "plazos_vigilados",
            PlataformaDbContext.Esquema,
            tabla =>
            {
                tabla.HasCheckConstraint(
                    "ck_plazos_vigilados_datos_academicos",
                    "(tipo_plazo NOT IN ('ENTREGA_REPORTE_ACADEMICO', 'REVISION_SUSPENSION')) OR (beca_id IS NOT NULL AND periodo_academico_id IS NOT NULL)");
                tabla.HasCheckConstraint(
                    "ck_plazos_vigilados_datos_comite",
                    "(tipo_plazo <> 'EVALUACION_COMITE') OR (convocatoria_id IS NOT NULL AND codigo_expediente IS NOT NULL AND nombre_programa IS NOT NULL)");
                tabla.HasCheckConstraint(
                    "ck_plazos_vigilados_tipo_plazo",
                    "tipo_plazo IN ('EVALUACION_COMITE', 'ENTREGA_REPORTE_ACADEMICO', 'SUBSANACION_DOCUMENTAL', 'ACEPTACION_OFERTA', 'SOLICITUD_RENOVACION', 'REVISION_SUSPENSION')");
            });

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
            .HasColumnName("convocatoria_id");

        builder.Property(p => p.CodigoExpediente)
            .HasColumnName("codigo_expediente")
            .HasMaxLength(PlazoVigilado.LongitudMaximaCodigoExpediente);

        builder.Property(p => p.NombrePrograma)
            .HasColumnName("nombre_programa")
            .HasMaxLength(PlazoVigilado.LongitudMaximaNombrePrograma);

        builder.Property(p => p.BecaId)
            .HasColumnName("beca_id");

        builder.Property(p => p.PeriodoAcademicoId)
            .HasColumnName("periodo_academico_id");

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

        builder.HasIndex(p => p.ReferenciaId)
            .IsUnique()
            .HasFilter("tipo_plazo = 'REVISION_SUSPENSION'")
            .HasDatabaseName("ux_plazos_vigilados_revision_suspension");

        builder.HasIndex(p => new { p.TipoPlazo, p.Cumplido, p.FechaLimite })
            .HasDatabaseName("ix_plazos_vigilados_pendientes");

        builder.HasIndex(p => new { p.TipoPlazo, p.BecaId, p.PeriodoAcademicoId })
            .HasFilter("beca_id IS NOT NULL AND periodo_academico_id IS NOT NULL")
            .HasDatabaseName("ix_plazos_vigilados_beca_periodo");
    }
}
