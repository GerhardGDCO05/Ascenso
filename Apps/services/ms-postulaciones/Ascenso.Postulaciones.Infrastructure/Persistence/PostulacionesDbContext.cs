using Ascenso.Postulaciones.Domain.Asignaciones.Agregados;
using Ascenso.Postulaciones.Domain.Asignaciones.Entidades;
using Ascenso.Postulaciones.Domain.Borradores.Agregados;
using Ascenso.Postulaciones.Domain.Borradores.Entidades;
using Ascenso.Postulaciones.Domain.Comites.Agregados;
using Ascenso.Postulaciones.Domain.Comites.Entidades;
using Ascenso.Postulaciones.Domain.ConflictosInteres.Agregados;
using Ascenso.Postulaciones.Domain.Consolidacion.Agregados;
using Ascenso.Postulaciones.Domain.Evaluaciones.Agregados;
using Ascenso.Postulaciones.Domain.Evaluaciones.Entidades;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.ListaEspera.Agregados;
using Ascenso.Postulaciones.Domain.Postulaciones.Agregados;
using Ascenso.Postulaciones.Domain.Postulaciones.Entidades;
using Ascenso.Postulaciones.Domain.Postulantes.Agregados;
using Ascenso.Postulaciones.Domain.Postulantes.Entidades;
using Ascenso.Postulaciones.Domain.Rubricas.Agregados;
using Ascenso.Postulaciones.Domain.Rubricas.Entidades;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Postulaciones.Infrastructure.Persistence;

/// <summary>
/// Contexto de persistencia del microservicio de postulaciones, admisión y matrícula.
/// </summary>
public sealed class PostulacionesDbContext : DbContext, IUnitOfWork
{
    public const string Esquema = "postulaciones";

    public PostulacionesDbContext(DbContextOptions<PostulacionesDbContext> options)
        : base(options)
    {
    }

    public DbSet<Postulante> Postulantes => Set<Postulante>();

    public DbSet<BorradorPostulacion> BorradoresPostulacion => Set<BorradorPostulacion>();

    public DbSet<DocumentoSoporteBorrador> DocumentosSoporteBorrador => Set<DocumentoSoporteBorrador>();

    public DbSet<Postulacion> Postulaciones => Set<Postulacion>();

    public DbSet<DocumentoPostulacion> DocumentosPostulacion => Set<DocumentoPostulacion>();

    public DbSet<HistorialDocumentoPostulacion> HistorialDocumentosPostulacion => Set<HistorialDocumentoPostulacion>();

    public DbSet<VerificacionElegibilidad> VerificacionesElegibilidad => Set<VerificacionElegibilidad>();

    public DbSet<HistorialEstadoPostulacion> HistorialEstadosPostulacion => Set<HistorialEstadoPostulacion>();

    public DbSet<MiembroFamiliar> MiembrosFamiliares => Set<MiembroFamiliar>();

    public DbSet<RubricaEvaluacion> Rubricas => Set<RubricaEvaluacion>();

    public DbSet<CriterioEvaluacion> CriteriosEvaluacion => Set<CriterioEvaluacion>();

    public DbSet<ComiteEvaluador> ComitesEvaluadores => Set<ComiteEvaluador>();

    public DbSet<MiembroComite> MiembrosComite => Set<MiembroComite>();

    public DbSet<AsignacionEvaluacion> AsignacionesEvaluacion => Set<AsignacionEvaluacion>();

    public DbSet<AutorizacionExcepcionEvaluadorUnico> ExcepcionesEvaluadorUnico => Set<AutorizacionExcepcionEvaluadorUnico>();

    public DbSet<Evaluacion> Evaluaciones => Set<Evaluacion>();

    public DbSet<CalificacionCriterio> CalificacionesCriterio => Set<CalificacionCriterio>();

    public DbSet<ResultadoConsolidadoRanking> ResultadosConsolidadosRanking => Set<ResultadoConsolidadoRanking>();

    public DbSet<EntradaListaEspera> EntradasListaEspera => Set<EntradaListaEspera>();

    public DbSet<ConflictoInteres> ConflictosInteres => Set<ConflictoInteres>();

    public async Task<int> GuardarCambiosAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return await SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new ExcepcionConflictoConcurrencia(ex.Message);
        }
        catch (DbUpdateException ex)
        {
            var excepcionTraducida = TraductorExcepcionesPersistencia.TraducirSiAplica(ex);
            if (excepcionTraducida is not null)
            {
                throw excepcionTraducida;
            }

            throw;
        }
    }

    public async Task EjecutarEnTransaccionAsync(
        Func<CancellationToken, Task> operacion,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operacion);

        if (Database.CurrentTransaction is not null)
        {
            await operacion(cancellationToken);
            return;
        }

        await using var transaccion = await Database.BeginTransactionAsync(cancellationToken);
        await operacion(cancellationToken);
        await transaccion.CommitAsync(cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        base.OnModelCreating(modelBuilder);

        modelBuilder.HasDefaultSchema(Esquema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PostulacionesDbContext).Assembly);
    }
}
