using Ascenso.Plataforma.Domain.Calendario.Agregados;
using Ascenso.Plataforma.Domain.Calendario.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ascenso.Plataforma.Infrastructure.Persistence.Configuraciones;

internal sealed class PeriodoAcademicoConfiguracion : IEntityTypeConfiguration<PeriodoAcademico>
{
    public void Configure(EntityTypeBuilder<PeriodoAcademico> builder)
    {
        builder.ToTable(
            "periodos_academicos",
            PlataformaDbContext.Esquema,
            tabla =>
            {
                tabla.HasCheckConstraint("ck_periodos_academicos_rango_fechas", "fecha_inicio < fecha_fin");
                tabla.HasCheckConstraint("ck_periodos_academicos_orden_positivo", "orden_secuencia > 0");
            });

        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(p => p.Codigo)
            .HasColumnName("codigo")
            .HasMaxLength(PeriodoAcademico.LongitudMaximaCodigo)
            .IsRequired();

        builder.Property(p => p.Nombre)
            .HasColumnName("nombre")
            .HasMaxLength(PeriodoAcademico.LongitudMaximaNombre)
            .IsRequired();

        builder.Property(p => p.OrdenSecuencia)
            .HasColumnName("orden_secuencia")
            .IsRequired();

        builder.Property(p => p.FechaInicio)
            .HasColumnName("fecha_inicio")
            .IsRequired();

        builder.Property(p => p.FechaFin)
            .HasColumnName("fecha_fin")
            .IsRequired();

        builder.Property(p => p.Estado)
            .HasColumnName("estado")
            .HasMaxLength(20)
            .HasConversion(
                valor => valor.ACodigo(),
                texto => EstadoPeriodoExtensions.DesdeCodigo(texto))
            .IsRequired();

        builder.Property(p => p.EsActual)
            .HasColumnName("es_actual")
            .IsRequired();

        builder.Property(p => p.MotivoUltimaExtension)
            .HasColumnName("motivo_ultima_extension")
            .HasMaxLength(PeriodoAcademico.LongitudMaximaMotivo);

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

        builder.Ignore(p => p.EventosDominio);

        builder.HasIndex(p => p.Codigo)
            .IsUnique()
            .HasDatabaseName("ux_periodos_academicos_codigo");

        builder.HasIndex(p => p.OrdenSecuencia)
            .IsUnique()
            .HasDatabaseName("ux_periodos_academicos_orden_secuencia");

        builder.HasIndex(p => p.EsActual)
            .IsUnique()
            .HasFilter("es_actual = true")
            .HasDatabaseName("ux_periodos_academicos_unico_actual");
    }
}
