using Ascenso.Auditoria.Domain.Reportes.Financiero;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Configuraciones;

public sealed class FinancieroConfiguracion : IEntityTypeConfiguration<CorteFinanciero>, IEntityTypeConfiguration<ExportacionFinanciera>
{
    public void Configure(EntityTypeBuilder<CorteFinanciero> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("corte_financiero");
        builder.HasKey(x => x.EventoId).HasName("pk_corte_financiero");
        builder.Property(x => x.EventoId).ValueGeneratedNever();
        builder.HasIndex(x => new { x.ProgramaBecaId, x.Version }).IsUnique();
        builder.HasIndex(x => new { x.ProgramaBecaId, x.PeriodoAcademicoId, x.TipoOperacion });
        foreach (var campo in builder.Metadata.GetProperties())
        {
            campo.SetColumnName(System.Text.Json.JsonNamingPolicy.SnakeCaseLower.ConvertName(campo.Name));
        }
    }

    public void Configure(EntityTypeBuilder<ExportacionFinanciera> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("exportacion_financiera");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.EventoId).HasColumnName("evento_id");
        builder.Property(x => x.GeneradaEn).HasColumnName("generada_en");
        builder.Property(x => x.GeneradoPorUsuarioId).HasColumnName("generado_por_usuario_id");
        builder.Property(x => x.HashArchivoSha256).HasColumnName("hash_archivo_sha256").HasMaxLength(64);
        builder.HasOne<CorteFinanciero>().WithMany().HasForeignKey(x => x.EventoId).OnDelete(DeleteBehavior.Restrict);
    }
}
