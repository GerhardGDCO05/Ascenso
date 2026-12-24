using Ascenso.Plataforma.Domain.SeguridadOtp.Agregados;
using Ascenso.Plataforma.Domain.SeguridadOtp.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ascenso.Plataforma.Infrastructure.Persistence.Configuraciones;

internal sealed class AutorizacionOtpConfiguracion : IEntityTypeConfiguration<AutorizacionOTP>
{
    public const string IndiceUnicoClaveIdempotencia = "ux_autorizaciones_otp_clave_idempotencia";
    public const string IndiceUsuarioBloqueo = "ix_autorizaciones_otp_usuario_bloqueo";

    public void Configure(EntityTypeBuilder<AutorizacionOTP> builder)
    {
        builder.ToTable(
            "autorizaciones_otp",
            PlataformaDbContext.Esquema,
            tabla =>
            {
                tabla.HasCheckConstraint(
                    "ck_autorizaciones_otp_bloqueo_fecha",
                    "(estado <> 'BLOQUEADA') OR (bloqueado_hasta IS NOT NULL)");
                tabla.HasCheckConstraint(
                    "ck_autorizaciones_otp_canal",
                    "canal IN ('CORREO_ELECTRONICO')");
                tabla.HasCheckConstraint(
                    "ck_autorizaciones_otp_consumo_completo",
                    "(estado <> 'CONSUMIDA') OR (recibo_consumo_id IS NOT NULL AND clave_idempotencia IS NOT NULL AND fecha_consumo IS NOT NULL)");
                tabla.HasCheckConstraint(
                    "ck_autorizaciones_otp_estado",
                    "estado IN ('PENDIENTE', 'CONSUMIDA', 'EXPIRADA', 'BLOQUEADA')");
                tabla.HasCheckConstraint(
                    "ck_autorizaciones_otp_intentos",
                    "intentos_fallidos >= 0 AND max_intentos > 0");
                tabla.HasCheckConstraint(
                    "ck_autorizaciones_otp_operacion",
                    "operacion IN ('CONFIRMAR_DESEMBOLSO', 'REVOCAR_BECA', 'MODIFICAR_DATOS_PAGO')");
            });

        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(a => a.UsuarioId)
            .HasColumnName("usuario_id")
            .IsRequired();

        builder.Property(a => a.Operacion)
            .HasColumnName("operacion")
            .HasMaxLength(AutorizacionOTP.LongitudMaximaOperacion)
            .HasConversion(
                valor => valor.ACodigo(),
                texto => TipoOperacionOtpExtensions.DesdeCodigo(texto))
            .IsRequired();

        builder.Property(a => a.RecursoTipo)
            .HasColumnName("recurso_tipo")
            .HasMaxLength(AutorizacionOTP.LongitudMaximaRecursoTipo)
            .IsRequired();

        builder.Property(a => a.RecursoId)
            .HasColumnName("recurso_id")
            .IsRequired();

        builder.Property(a => a.HuellaPayload)
            .HasColumnName("huella_payload")
            .HasMaxLength(AutorizacionOTP.LongitudMaximaHuellaPayload)
            .IsRequired();

        builder.Property(a => a.HuellaVinculacion)
            .HasColumnName("huella_vinculacion")
            .HasMaxLength(AutorizacionOTP.LongitudHuellaVinculacion)
            .IsRequired();

        builder.Property(a => a.CodigoHash)
            .HasColumnName("codigo_hash")
            .HasMaxLength(AutorizacionOTP.LongitudMaximaCodigoHash)
            .IsRequired();

        builder.Property(a => a.Canal)
            .HasColumnName("canal")
            .HasMaxLength(AutorizacionOTP.LongitudMaximaCanal)
            .HasConversion(
                valor => valor.ACodigo(),
                texto => CanalOtpExtensions.DesdeCodigo(texto))
            .IsRequired();

        builder.Property(a => a.Estado)
            .HasColumnName("estado")
            .HasMaxLength(AutorizacionOTP.LongitudMaximaEstado)
            .HasConversion(
                valor => valor.ACodigo(),
                texto => EstadoOtpExtensions.DesdeCodigo(texto))
            .IsRequired();

        builder.Property(a => a.FechaGeneracion)
            .HasColumnName("fecha_generacion")
            .IsRequired();

        builder.Property(a => a.FechaExpiracion)
            .HasColumnName("fecha_expiracion")
            .IsRequired();

        builder.Property(a => a.FechaConsumo)
            .HasColumnName("fecha_consumo");

        builder.Property(a => a.IntentosFallidos)
            .HasColumnName("intentos_fallidos")
            .IsRequired();

        builder.Property(a => a.MaxIntentos)
            .HasColumnName("max_intentos")
            .IsRequired();

        builder.Property(a => a.BloqueadoHasta)
            .HasColumnName("bloqueado_hasta");

        builder.Property(a => a.IpSolicitud)
            .HasColumnName("ip_solicitud")
            .HasMaxLength(AutorizacionOTP.LongitudMaximaIpSolicitud);

        builder.Property(a => a.ReciboConsumoId)
            .HasColumnName("recibo_consumo_id");

        builder.Property(a => a.ClaveIdempotencia)
            .HasColumnName("clave_idempotencia")
            .HasMaxLength(AutorizacionOTP.LongitudMaximaClaveIdempotencia);

        builder.Property(a => a.FechaCreacion)
            .HasColumnName("fecha_creacion")
            .IsRequired();

        builder.Property(a => a.UsuarioCreacionId)
            .HasColumnName("usuario_creacion_id")
            .IsRequired();

        builder.Property(a => a.FechaUltimaModificacion)
            .HasColumnName("fecha_ultima_modificacion")
            .IsRequired();

        builder.Property(a => a.UsuarioModificacionId)
            .HasColumnName("usuario_modificacion_id")
            .IsRequired();

        builder.Property(a => a.Version)
            .HasColumnName("version")
            .IsConcurrencyToken()
            .IsRequired();

        builder.Ignore(a => a.EventosDominio);

        builder.HasIndex(a => a.ClaveIdempotencia)
            .IsUnique()
            .HasFilter("clave_idempotencia IS NOT NULL")
            .HasDatabaseName(IndiceUnicoClaveIdempotencia);

        builder.HasIndex(a => new { a.UsuarioId, a.BloqueadoHasta })
            .HasDatabaseName(IndiceUsuarioBloqueo);
    }
}
