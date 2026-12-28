using Ascenso.Plataforma.Domain.Comunicaciones.Entidades;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ascenso.Plataforma.Infrastructure.Persistence.Configuraciones;

internal sealed class ExpedienteDestinatarioConfiguracion : IEntityTypeConfiguration<ExpedienteDestinatario>
{
    public void Configure(EntityTypeBuilder<ExpedienteDestinatario> builder)
    {
        builder.ToTable(
            "expedientes_destinatario",
            PlataformaDbContext.Esquema,
            tabla => tabla.HasCheckConstraint(
                "ck_expedientes_destinatario_tipo",
                "tipo_expediente IN ('POSTULACION', 'BECA')"));

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.TipoExpediente)
            .HasColumnName("tipo_expediente")
            .HasMaxLength(20)
            .HasConversion(
                valor => valor == TipoExpedienteDestinatario.Postulacion ? "POSTULACION" : "BECA",
                texto => texto == "POSTULACION" ? TipoExpedienteDestinatario.Postulacion : TipoExpedienteDestinatario.Beca)
            .IsRequired();

        builder.Property(e => e.ExpedienteId)
            .HasColumnName("expediente_id")
            .IsRequired();

        builder.Property(e => e.PostulanteId)
            .HasColumnName("postulante_id")
            .IsRequired();

        builder.Property(e => e.ProgramaBecaId)
            .HasColumnName("programa_beca_id");

        builder.Property(e => e.PeriodoAcademicoId)
            .HasColumnName("periodo_academico_id");

        builder.Property(e => e.CodigoExpediente)
            .HasColumnName("codigo_expediente")
            .HasMaxLength(ExpedienteDestinatario.LongitudMaximaCodigoExpediente);

        builder.Property(e => e.FechaCreacion)
            .HasColumnName("fecha_creacion")
            .IsRequired();

        builder.Property(e => e.UsuarioCreacionId)
            .HasColumnName("usuario_creacion_id")
            .IsRequired();

        builder.Property(e => e.FechaUltimaModificacion)
            .HasColumnName("fecha_ultima_modificacion")
            .IsRequired();

        builder.Property(e => e.UsuarioModificacionId)
            .HasColumnName("usuario_modificacion_id")
            .IsRequired();

        builder.Property(e => e.Version)
            .HasColumnName("version")
            .IsConcurrencyToken()
            .IsRequired();

        builder.HasIndex(e => new { e.TipoExpediente, e.ExpedienteId })
            .IsUnique()
            .HasDatabaseName("ux_expedientes_destinatario_expediente");
    }
}
