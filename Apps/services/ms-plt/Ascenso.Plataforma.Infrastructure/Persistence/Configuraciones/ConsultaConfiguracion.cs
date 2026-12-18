using Ascenso.Plataforma.Application.Mensajeria.Servicios;
using Ascenso.Plataforma.Domain.Mensajeria.Agregados;
using Ascenso.Plataforma.Domain.Mensajeria.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ascenso.Plataforma.Infrastructure.Persistence.Configuraciones;

internal sealed class ConsultaConfiguracion : IEntityTypeConfiguration<Consulta>
{
    public void Configure(EntityTypeBuilder<Consulta> builder)
    {
        builder.ToTable("consultas", PlataformaDbContext.Esquema);

        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(c => c.UsuarioSolicitanteId)
            .HasColumnName("usuario_solicitante_id")
            .IsRequired();

        builder.Property(c => c.TipoReferencia)
            .HasColumnName("tipo_referencia")
            .HasMaxLength(20)
            .HasConversion(
                valor => ConsultaMapeador.FormatearTipoReferencia(valor),
                texto => ParsearTipoReferencia(texto))
            .IsRequired();

        builder.Property(c => c.ReferenciaId)
            .HasColumnName("referencia_id")
            .IsRequired();

        builder.Property(c => c.PostulacionId)
            .HasColumnName("postulacion_id");

        builder.Property(c => c.BecaId)
            .HasColumnName("beca_id");

        builder.Property(c => c.ProgramaId)
            .HasColumnName("programa_id")
            .IsRequired();

        builder.Property(c => c.Asunto)
            .HasColumnName("asunto")
            .HasMaxLength(Consulta.LongitudMaximaAsunto)
            .IsRequired();

        builder.Property(c => c.Estado)
            .HasColumnName("estado")
            .HasMaxLength(20)
            .HasConversion(
                valor => ConsultaMapeador.FormatearEstado(valor),
                texto => ParsearEstado(texto))
            .IsRequired();

        builder.Property(c => c.CoordinadorAsignadoId)
            .HasColumnName("coordinador_asignado_id");

        builder.Property(c => c.FechaUltimoMensaje)
            .HasColumnName("fecha_ultimo_mensaje")
            .IsRequired();

        builder.Property(c => c.UsuarioCierreId)
            .HasColumnName("usuario_cierre_id");

        builder.Property(c => c.FechaCierreUtc)
            .HasColumnName("fecha_cierre_utc");

        builder.Property(c => c.NotaInternaCierre)
            .HasColumnName("nota_interna_cierre")
            .HasMaxLength(Consulta.LongitudMaximaNotaInternaCierre);

        builder.Property(c => c.FechaCreacion)
            .HasColumnName("fecha_creacion")
            .IsRequired();

        builder.Property(c => c.UsuarioCreacionId)
            .HasColumnName("usuario_creacion_id")
            .IsRequired();

        builder.Property(c => c.FechaUltimaModificacion)
            .HasColumnName("fecha_ultima_modificacion")
            .IsRequired();

        builder.Property(c => c.UsuarioModificacionId)
            .HasColumnName("usuario_modificacion_id")
            .IsRequired();

        builder.Property(c => c.Version)
            .HasColumnName("version")
            .IsConcurrencyToken()
            .IsRequired();

        builder.Ignore(c => c.EventosDominio);

        builder.HasMany(c => c.Mensajes)
            .WithOne()
            .HasForeignKey(m => m.ConsultaId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Navigation(c => c.Mensajes)
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(c => new { c.UsuarioSolicitanteId, c.FechaUltimoMensaje })
            .HasDatabaseName("ix_consultas_usuario_solicitante_fecha");

        builder.HasIndex(c => new { c.TipoReferencia, c.ReferenciaId })
            .HasDatabaseName("ix_consultas_tipo_referencia_referencia");

        builder.HasIndex(c => new { c.ProgramaId, c.Estado })
            .HasDatabaseName("ix_consultas_programa_estado");
    }

    private static TipoReferenciaConsulta ParsearTipoReferencia(string texto)
        => ConsultaMapeador.TryParsearTipoReferencia(texto, out var tipo)
            ? tipo
            : throw new InvalidOperationException($"Tipo de referencia de consulta inválido en base de datos: '{texto}'.");

    private static EstadoConsulta ParsearEstado(string texto)
        => ConsultaMapeador.TryParsearEstado(texto, out var estado)
            ? estado
            : throw new InvalidOperationException($"Estado de consulta inválido en base de datos: '{texto}'.");
}
