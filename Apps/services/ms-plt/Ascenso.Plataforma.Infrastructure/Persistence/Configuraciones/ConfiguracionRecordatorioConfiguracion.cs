using Ascenso.Plataforma.Domain.Comunicaciones.Agregados;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ascenso.Plataforma.Infrastructure.Persistence.Configuraciones;

internal sealed class ConfiguracionRecordatorioConfiguracion : IEntityTypeConfiguration<ConfiguracionRecordatorio>
{
    public void Configure(EntityTypeBuilder<ConfiguracionRecordatorio> builder)
    {
        builder.ToTable("configuraciones_recordatorio", PlataformaDbContext.Esquema);

        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(c => c.ProgramaBecaId)
            .HasColumnName("programa_beca_id")
            .IsRequired();

        builder.Property(c => c.TipoPlazo)
            .HasColumnName("tipo_plazo")
            .HasMaxLength(40)
            .HasConversion(
                valor => FormatearTipoPlazo(valor),
                texto => ParsearTipoPlazo(texto))
            .IsRequired();

        builder.Ignore(c => c.DiasAnticipacion);
        builder.Property<int[]>("_diasAnticipacion")
            .UsePropertyAccessMode(PropertyAccessMode.Field)
            .HasColumnName("dias_anticipacion")
            .HasColumnType("integer[]")
            .IsRequired();

        builder.Property(c => c.Canal)
            .HasColumnName("canal")
            .HasMaxLength(40)
            .HasConversion(
                valor => FormatearCanal(valor),
                texto => ParsearCanal(texto))
            .IsRequired();

        builder.Property(c => c.ExcluirSiCumplido)
            .HasColumnName("excluir_si_cumplido")
            .IsRequired();

        builder.Property(c => c.Activo)
            .HasColumnName("activo")
            .IsRequired();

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

        builder.HasIndex(c => new { c.ProgramaBecaId, c.TipoPlazo })
            .IsUnique()
            .HasDatabaseName("ux_configuraciones_recordatorio_programa_tipo");
    }

    internal static string FormatearTipoPlazo(TipoPlazoVencimiento valor) => valor switch
    {
        TipoPlazoVencimiento.EvaluacionComite => "EVALUACION_COMITE",
        TipoPlazoVencimiento.EntregaReporteAcademico => "ENTREGA_REPORTE_ACADEMICO",
        TipoPlazoVencimiento.SubsanacionDocumental => "SUBSANACION_DOCUMENTAL",
        TipoPlazoVencimiento.AceptacionOferta => "ACEPTACION_OFERTA",
        TipoPlazoVencimiento.SolicitudRenovacion => "SOLICITUD_RENOVACION",
        TipoPlazoVencimiento.RevisionSuspension => "REVISION_SUSPENSION",
        _ => throw new InvalidOperationException($"Tipo de plazo no soportado: {valor}.")
    };

    internal static TipoPlazoVencimiento ParsearTipoPlazo(string texto) => texto switch
    {
        "EVALUACION_COMITE" => TipoPlazoVencimiento.EvaluacionComite,
        "ENTREGA_REPORTE_ACADEMICO" => TipoPlazoVencimiento.EntregaReporteAcademico,
        "SUBSANACION_DOCUMENTAL" => TipoPlazoVencimiento.SubsanacionDocumental,
        "ACEPTACION_OFERTA" => TipoPlazoVencimiento.AceptacionOferta,
        "SOLICITUD_RENOVACION" => TipoPlazoVencimiento.SolicitudRenovacion,
        "REVISION_SUSPENSION" => TipoPlazoVencimiento.RevisionSuspension,
        _ => throw new InvalidOperationException($"Valor tipo_plazo inválido en BD: '{texto}'.")
    };

    internal static string FormatearCanal(CanalNotificacion valor) => valor switch
    {
        CanalNotificacion.CorreoEInterna => "CORREO_E_INTERNA",
        _ => throw new InvalidOperationException($"Canal no soportado: {valor}.")
    };

    internal static CanalNotificacion ParsearCanal(string texto) => texto switch
    {
        "CORREO_E_INTERNA" => CanalNotificacion.CorreoEInterna,
        _ => throw new InvalidOperationException($"Valor canal inválido en BD: '{texto}'.")
    };
}
