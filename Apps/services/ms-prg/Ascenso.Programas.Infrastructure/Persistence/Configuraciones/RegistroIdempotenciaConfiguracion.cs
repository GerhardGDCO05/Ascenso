using Ascenso.Programas.Infrastructure.Persistence.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ascenso.Programas.Infrastructure.Persistence.Configuraciones;

internal sealed class RegistroIdempotenciaConfiguracion : IEntityTypeConfiguration<RegistroIdempotencia>
{
    public const string IndiceUnicoClaveOperacion = "ux_idempotencia_operaciones_clave_operacion";

    public void Configure(EntityTypeBuilder<RegistroIdempotencia> builder)
    {
        builder.ToTable("idempotencia_operaciones");

        builder.HasKey(registro => registro.Id).HasName("pk_idempotencia_operaciones");

        builder.Property(registro => registro.Id)
            .HasColumnName("id")
            .HasColumnType("uuid")
            .ValueGeneratedNever();

        builder.Property(registro => registro.ClaveIdempotencia)
            .HasColumnName("clave_idempotencia")
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(registro => registro.Operacion)
            .HasColumnName("operacion")
            .HasMaxLength(64)
            .IsRequired();

        builder.Property(registro => registro.HuellaPayload)
            .HasColumnName("huella_payload")
            .HasMaxLength(64)
            .IsRequired();

        builder.Property(registro => registro.EstadoHttp)
            .HasColumnName("estado_http")
            .IsRequired();

        builder.Property(registro => registro.RespuestaJson)
            .HasColumnName("respuesta_json")
            .HasColumnType("jsonb")
            .IsRequired();

        builder.Property(registro => registro.FechaCreacion)
            .HasColumnName("fecha_creacion")
            .HasColumnType("timestamptz")
            .IsRequired();

        builder.HasIndex(registro => new { registro.ClaveIdempotencia, registro.Operacion })
            .IsUnique()
            .HasDatabaseName(IndiceUnicoClaveOperacion);

        builder.HasIndex(registro => registro.FechaCreacion)
            .HasDatabaseName("ix_idempotencia_operaciones_fecha_creacion");
    }
}
