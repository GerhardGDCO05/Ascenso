using Ascenso.Auditoria.Domain.Auditoria.Agregados;
using Ascenso.Auditoria.Domain.AuditoriaExterna.Agregados;
using Ascenso.Auditoria.Domain.Consentimientos.Agregados;
using Ascenso.Auditoria.Domain.Historial.Agregados;
using Ascenso.Auditoria.Domain.Indicadores.Agregados;
using Ascenso.Auditoria.Domain.Indicadores.Entidades;
using Ascenso.Auditoria.Domain.Reportes.Agregados;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Auditoria.Infrastructure.Adapters.Persistence;

/// <summary>
/// Contexto de EF Core de MS-AUD. Todas las tablas viven en el esquema <c>audit</c>.
/// </summary>
public sealed class AuditoriaDbContext : DbContext
{
    public const string Esquema = "audit";

    public AuditoriaDbContext(DbContextOptions<AuditoriaDbContext> options)
        : base(options)
    {
    }

    public DbSet<RegistroAuditoria> RegistrosAuditoria => Set<RegistroAuditoria>();

    public DbSet<EventoHistorialBecario> EventosHistorialBecario => Set<EventoHistorialBecario>();

    public DbSet<RegistroAccesoConsulta> RegistrosAccesoConsulta => Set<RegistroAccesoConsulta>();

    public DbSet<HechoReporteInstitucional> HechosReporte => Set<HechoReporteInstitucional>();

    public DbSet<ConsentimientoDatosBecario> ConsentimientosDatosBecario => Set<ConsentimientoDatosBecario>();

    public DbSet<ExportacionReporteImpacto> ExportacionesReporteImpacto => Set<ExportacionReporteImpacto>();

    public DbSet<PlantillaExportacionAuditoria> PlantillasExportacion => Set<PlantillaExportacionAuditoria>();

    public DbSet<ExportacionAuditoriaExterna> ExportacionesAuditoriaExterna => Set<ExportacionAuditoriaExterna>();

    public DbSet<EventoProcesadoIndicador> EventosProcesadosIndicador => Set<EventoProcesadoIndicador>();

    public DbSet<IndicadorDireccion> IndicadoresDireccion => Set<IndicadorDireccion>();

    public DbSet<IndicadorDireccionPresupuesto> IndicadoresDireccionPresupuesto => Set<IndicadorDireccionPresupuesto>();

    public DbSet<EstadoBecaIndicador> EstadosBecaIndicador => Set<EstadoBecaIndicador>();

    public DbSet<EstadoPostulacionIndicador> EstadosPostulacionIndicador => Set<EstadoPostulacionIndicador>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        base.OnModelCreating(modelBuilder);

        modelBuilder.HasDefaultSchema(Esquema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AuditoriaDbContext).Assembly);
    }
}
