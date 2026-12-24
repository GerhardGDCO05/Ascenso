using Ascenso.Programas.Domain.Programas.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ascenso.Programas.Infrastructure.Persistence.Configuraciones;

internal sealed class CalendarioAcademicoProgramaConfiguracion : IEntityTypeConfiguration<CalendarioAcademicoPrograma>
{
    public void Configure(EntityTypeBuilder<CalendarioAcademicoPrograma> builder)
    {
        builder.ToTable("calendarios_academicos_programa", tabla =>
        {
            tabla.HasCheckConstraint(
                "ck_calendarios_academicos_ventana_renovacion",
                "(ventana_renovacion_inicio IS NULL AND ventana_renovacion_fin IS NULL) OR (ventana_renovacion_inicio IS NOT NULL AND ventana_renovacion_fin IS NOT NULL AND ventana_renovacion_fin >= ventana_renovacion_inicio)");
            tabla.HasCheckConstraint(
                "ck_calendarios_academicos_periodo_siguiente_distinto",
                "periodo_siguiente_id IS NULL OR periodo_siguiente_id <> periodo_academico_id");
        });

        builder.HasKey(calendario => calendario.Id).HasName("pk_calendarios_academicos_programa");

        ConfiguracionPersistencia.ConfigurarEntidadAuditable(builder);

        builder.Property(calendario => calendario.ProgramaBecaId)
            .HasColumnName("programa_beca_id")
            .HasColumnType("uuid")
            .IsRequired();

        builder.Property(calendario => calendario.PeriodoAcademicoId)
            .HasColumnName("periodo_academico_id")
            .HasColumnType("uuid")
            .IsRequired();

        builder.Property(calendario => calendario.FechaLimiteReporteAcademico)
            .HasColumnName("fecha_limite_reporte_academico")
            .HasColumnType("date")
            .IsRequired();

        builder.Property(calendario => calendario.VentanaRenovacionInicio)
            .HasColumnName("ventana_renovacion_inicio")
            .HasColumnType("date");

        builder.Property(calendario => calendario.VentanaRenovacionFin)
            .HasColumnName("ventana_renovacion_fin")
            .HasColumnType("date");

        builder.Property(calendario => calendario.PeriodoSiguienteId)
            .HasColumnName("periodo_siguiente_id")
            .HasColumnType("uuid");

        builder.Property(calendario => calendario.Activo)
            .HasColumnName("activo")
            .IsRequired();

        builder.HasIndex(calendario => new { calendario.ProgramaBecaId, calendario.PeriodoAcademicoId })
            .IsUnique()
            .HasDatabaseName("ux_calendarios_academicos_programa_periodo");
    }
}
