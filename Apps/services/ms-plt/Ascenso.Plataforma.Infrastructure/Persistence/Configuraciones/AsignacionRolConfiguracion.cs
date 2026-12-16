using Ascenso.Plataforma.Domain.Identidad.Entidades;
using Ascenso.Plataforma.Domain.Identidad.Enums;
using Ascenso.Plataforma.Domain.Rbac.Agregados;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ascenso.Plataforma.Infrastructure.Persistence.Configuraciones;

internal sealed class AsignacionRolConfiguracion : IEntityTypeConfiguration<AsignacionRol>
{
    public void Configure(EntityTypeBuilder<AsignacionRol> builder)
    {
        builder.ToTable("asignaciones_roles", PlataformaDbContext.Esquema);

        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(a => a.UsuarioId)
            .HasColumnName("usuario_id")
            .IsRequired();

        builder.Property(a => a.RolId)
            .HasColumnName("rol_id")
            .IsRequired();

        builder.Property(a => a.CodigoRol)
            .HasColumnName("codigo_rol")
            .HasMaxLength(Rol.LongitudMaximaCodigo)
            .IsRequired();

        builder.Property(a => a.Alcance)
            .HasColumnName("alcance")
            .HasMaxLength(20)
            .HasConversion(
                valor => FormatearAlcance(valor),
                texto => ParsearAlcance(texto))
            .IsRequired();

        builder.Property(a => a.ProgramaBecaId)
            .HasColumnName("programa_beca_id");

        builder.Property(a => a.FechaAsignacionUtc)
            .HasColumnName("fecha_asignacion_utc")
            .IsRequired();

        builder.HasOne<Rol>()
            .WithMany()
            .HasForeignKey(a => a.RolId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(a => new { a.UsuarioId, a.RolId })
            .HasDatabaseName("ix_asignaciones_roles_usuario_rol");

        builder.HasIndex(a => a.ProgramaBecaId)
            .HasDatabaseName("ix_asignaciones_roles_programa");
    }

    private static string FormatearAlcance(AlcanceRol alcance) => alcance switch
    {
        AlcanceRol.Global => "GLOBAL",
        AlcanceRol.Programa => "PROGRAMA",
        _ => throw new InvalidOperationException($"Alcance de rol no soportado: {alcance}.")
    };

    private static AlcanceRol ParsearAlcance(string texto) => texto switch
    {
        "GLOBAL" => AlcanceRol.Global,
        "PROGRAMA" => AlcanceRol.Programa,
        _ => throw new InvalidOperationException($"Valor de alcance inválido en BD: '{texto}'.")
    };
}
