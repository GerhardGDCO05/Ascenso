using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Postulaciones.Entidades;
using Ascenso.Postulaciones.Domain.Postulaciones.ObjetosValor;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ascenso.Postulaciones.Infrastructure.Persistence.Configuraciones;

/// <summary>
/// Configuración de persistencia EF Core para el dictamen inmutable
/// <see cref="VerificacionElegibilidad"/> y sus detalles de reglas evaluadas.
/// </summary>
internal sealed class VerificacionElegibilidadConfiguracion : IEntityTypeConfiguration<VerificacionElegibilidad>
{
    public void Configure(EntityTypeBuilder<VerificacionElegibilidad> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("verificaciones_elegibilidad", tabla =>
        {
            tabla.HasCheckConstraint(
                "ck_verificaciones_elegibilidad_resultado_valido",
                $"resultado IN ({ConfiguracionPersistencia.ValoresSql<ResultadoElegibilidad>()})");
        });

        builder.HasKey(verificacion => verificacion.Id)
            .HasName("pk_verificaciones_elegibilidad");

        builder.Ignore(verificacion => verificacion.FechaVerificacion);

        builder.Property(verificacion => verificacion.Id)
            .HasColumnName("id")
            .HasColumnType("uuid")
            .ValueGeneratedNever();

        builder.Property(verificacion => verificacion.PostulacionId)
            .HasColumnName("postulacion_id")
            .HasColumnType("uuid")
            .IsRequired();

        builder.Property(verificacion => verificacion.FechaCreacion)
            .HasColumnName("fecha_verificacion")
            .HasColumnType("timestamptz")
            .IsRequired();

        builder.Property(verificacion => verificacion.UsuarioAutorId)
            .HasColumnName("usuario_actor_id")
            .HasColumnType("uuid")
            .IsRequired();

        builder.Property(verificacion => verificacion.CorrelacionId)
            .HasColumnName("correlacion_id")
            .HasColumnType("uuid")
            .IsRequired();

        builder.Property(verificacion => verificacion.Resultado)
            .HasColumnName("resultado")
            .ComoCodigoEnum()
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(verificacion => verificacion.EsElegible)
            .HasColumnName("es_elegible")
            .IsRequired();

        builder.Property(verificacion => verificacion.MotivoNoElegibilidad)
            .HasColumnName("motivo_no_elegibilidad")
            .HasMaxLength(2000);

        builder.Property(verificacion => verificacion.AnuladaPorCoordinador)
            .HasColumnName("anulada_por_coordinador")
            .IsRequired();

        builder.Property(verificacion => verificacion.CoordinadorAnuladorId)
            .HasColumnName("coordinador_anulador_id")
            .HasColumnType("uuid");

        builder.Property(verificacion => verificacion.JustificacionAnulacion)
            .HasColumnName("justificacion_anulacion")
            .HasMaxLength(1000);

        builder.Property(verificacion => verificacion.FechaAnulacion)
            .HasColumnName("fecha_anulacion")
            .HasColumnType("timestamptz");

        builder.OwnsMany(verificacion => verificacion.ReglasEvaluadas, detalle =>
        {
            detalle.ToTable("detalles_reglas_evaluadas", tabla =>
            {
                tabla.HasCheckConstraint(
                    "ck_detalles_reglas_evaluadas_codigo_valido",
                    $"codigo_regla IN ({ConfiguracionPersistencia.ValoresSql<CodigoReglaElegibilidad>()})");
            });

            detalle.WithOwner()
                .HasForeignKey("VerificacionElegibilidadId")
                .HasConstraintName("fk_detalles_reglas_evaluadas_verificaciones");

            detalle.Property<Guid>("VerificacionElegibilidadId")
                .HasColumnName("verificacion_elegibilidad_id")
                .HasColumnType("uuid")
                .IsRequired();

            detalle.Property(r => r.Codigo)
                .HasColumnName("codigo_regla")
                .ComoCodigoEnum()
                .HasMaxLength(40)
                .IsRequired();

            detalle.HasKey("VerificacionElegibilidadId", nameof(DetalleReglaEvaluada.Codigo))
                .HasName("pk_detalles_reglas_evaluadas");

            detalle.Property(r => r.Cumple)
                .HasColumnName("cumple")
                .IsRequired();

            detalle.Property(r => r.EsExcluyente)
                .HasColumnName("es_excluyente")
                .IsRequired();

            detalle.Property(r => r.ValorEsperado)
                .HasColumnName("valor_esperado")
                .HasMaxLength(255)
                .IsRequired();

            detalle.Property(r => r.ValorObtenido)
                .HasColumnName("valor_obtenido")
                .HasMaxLength(255)
                .IsRequired();

            detalle.Property(r => r.Mensaje)
                .HasColumnName("mensaje")
                .HasMaxLength(500)
                .IsRequired();
        });

        builder.Navigation(verificacion => verificacion.ReglasEvaluadas)
            .HasField("_reglasEvaluadas")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(verificacion => new { verificacion.PostulacionId, verificacion.FechaCreacion })
            .HasDatabaseName("ix_verificaciones_elegibilidad_postulacion_fecha");
    }
}
