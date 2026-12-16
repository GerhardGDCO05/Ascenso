using Ascenso.Plataforma.Domain.Identidad.Agregados;
using Ascenso.Plataforma.Domain.Identidad.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ascenso.Plataforma.Infrastructure.Persistence.Configuraciones;

internal sealed class UsuarioConfiguracion : IEntityTypeConfiguration<Usuario>
{
    public void Configure(EntityTypeBuilder<Usuario> builder)
    {
        builder.ToTable("usuarios", PlataformaDbContext.Esquema);

        builder.HasKey(u => u.Id);
        builder.Property(u => u.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(u => u.PersonaId)
            .HasColumnName("persona_id")
            .IsRequired();

        builder.Property(u => u.TipoUsuario)
            .HasColumnName("tipo_usuario")
            .HasMaxLength(40)
            .HasConversion(
                valor => FormatearTipoUsuario(valor),
                texto => ParsearTipoUsuario(texto))
            .IsRequired();

        builder.Property(u => u.EmailLogin)
            .HasColumnName("email_login")
            .HasMaxLength(Usuario.LongitudMaximaEmail)
            .IsRequired();

        builder.Property(u => u.EmailNormalizado)
            .HasColumnName("email_normalizado")
            .HasMaxLength(Usuario.LongitudMaximaEmail)
            .IsRequired();

        builder.Property(u => u.KeycloakSubjectId)
            .HasColumnName("keycloak_subject_id")
            .HasMaxLength(Usuario.LongitudMaximaKeycloakSubject);

        builder.Property(u => u.Estado)
            .HasColumnName("estado")
            .HasMaxLength(40)
            .HasConversion(
                valor => FormatearEstadoUsuario(valor),
                texto => ParsearEstadoUsuario(texto))
            .IsRequired();

        builder.Property(u => u.Requiere2FA)
            .HasColumnName("requiere_2fa")
            .IsRequired();

        builder.Property(u => u.UltimoAcceso)
            .HasColumnName("ultimo_acceso");

        builder.Property(u => u.FechaDesactivacionUtc)
            .HasColumnName("fecha_desactivacion_utc");

        builder.Property(u => u.MotivoDesactivacion)
            .HasColumnName("motivo_desactivacion")
            .HasMaxLength(Usuario.LongitudMaximaMotivoDesactivacion);

        builder.Property(u => u.FechaCreacion)
            .HasColumnName("fecha_creacion")
            .IsRequired();

        builder.Property(u => u.UsuarioCreacionId)
            .HasColumnName("usuario_creacion_id")
            .IsRequired();

        builder.Property(u => u.FechaUltimaModificacion)
            .HasColumnName("fecha_ultima_modificacion")
            .IsRequired();

        builder.Property(u => u.UsuarioModificacionId)
            .HasColumnName("usuario_modificacion_id")
            .IsRequired();

        builder.Property(u => u.Version)
            .HasColumnName("version")
            .IsConcurrencyToken()
            .IsRequired();

        builder.Ignore(u => u.EventosDominio);

        builder.HasOne(u => u.Persona)
            .WithOne()
            .HasForeignKey<Usuario>(u => u.PersonaId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(u => u.Asignaciones)
            .WithOne()
            .HasForeignKey(a => a.UsuarioId)
            .OnDelete(DeleteBehavior.Cascade);

        var navegacionAsignaciones = builder.Metadata.FindNavigation(nameof(Usuario.Asignaciones));
        navegacionAsignaciones?.SetPropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(u => u.PersonaId)
            .IsUnique()
            .HasDatabaseName("ux_usuarios_persona_id");

        builder.HasIndex(u => u.EmailNormalizado)
            .IsUnique()
            .HasDatabaseName("ux_usuarios_email_normalizado");

        builder.HasIndex(u => u.KeycloakSubjectId)
            .IsUnique()
            .HasFilter("keycloak_subject_id IS NOT NULL")
            .HasDatabaseName("ux_usuarios_keycloak_subject_id");
    }

    private static string FormatearTipoUsuario(TipoUsuario tipo) => tipo switch
    {
        TipoUsuario.Interno => "INTERNO",
        TipoUsuario.EnlaceInstitucional => "ENLACE_INSTITUCIONAL",
        _ => throw new InvalidOperationException($"Tipo de usuario no soportado: {tipo}.")
    };

    private static TipoUsuario ParsearTipoUsuario(string texto) => texto switch
    {
        "INTERNO" => TipoUsuario.Interno,
        "ENLACE_INSTITUCIONAL" => TipoUsuario.EnlaceInstitucional,
        _ => throw new InvalidOperationException($"Valor de tipo_usuario inválido en BD: '{texto}'.")
    };

    private static string FormatearEstadoUsuario(EstadoUsuario estado) => estado switch
    {
        EstadoUsuario.PendienteActivacion => "PENDIENTE_ACTIVACION",
        EstadoUsuario.Activo => "ACTIVO",
        EstadoUsuario.Inactivo => "INACTIVO",
        _ => throw new InvalidOperationException($"Estado de usuario no soportado: {estado}.")
    };

    private static EstadoUsuario ParsearEstadoUsuario(string texto) => texto switch
    {
        "PENDIENTE_ACTIVACION" => EstadoUsuario.PendienteActivacion,
        "ACTIVO" => EstadoUsuario.Activo,
        "INACTIVO" => EstadoUsuario.Inactivo,
        _ => throw new InvalidOperationException($"Valor de estado inválido en BD: '{texto}'.")
    };
}
