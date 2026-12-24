using Ascenso.Programas.Domain.Convocatorias.Agregados;
using Ascenso.Programas.Domain.Convocatorias.Entidades;
using Ascenso.Programas.Domain.Donantes.Agregados;
using Ascenso.Programas.Domain.Donantes.Entidades;
using Ascenso.Programas.Domain.Excepciones;
using Ascenso.Programas.Domain.Interfaces;
using Ascenso.Programas.Domain.Programas.Agregados;
using Ascenso.Programas.Domain.Programas.Entidades;
using Ascenso.Programas.Domain.Universidades.Agregados;
using Ascenso.Programas.Domain.Universidades.Entidades;
using Ascenso.Programas.Infrastructure.Persistence.Entidades;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Ascenso.Programas.Infrastructure.Persistence;

/// <summary>
/// Contexto de persistencia del microservicio de programas, donantes, convenios y presupuesto.
/// </summary>
public sealed class ProgramasDbContext : DbContext, IUnitOfWork
{
    public const string Esquema = "programas";

    public ProgramasDbContext(DbContextOptions<ProgramasDbContext> options)
        : base(options)
    {
    }

    public DbSet<Donante> Donantes => Set<Donante>();

    public DbSet<AporteDonante> AportesDonante => Set<AporteDonante>();

    public DbSet<UniversidadAliada> UniversidadesAliadas => Set<UniversidadAliada>();

    public DbSet<Convenio> ConveniosUniversidad => Set<Convenio>();

    public DbSet<CarreraElegible> CarrerasElegibles => Set<CarreraElegible>();

    public DbSet<CostoMatriculaReferencia> CostosMatriculaReferencia => Set<CostoMatriculaReferencia>();

    public DbSet<ProgramaBeca> ProgramasBeca => Set<ProgramaBeca>();

    public DbSet<AsignacionFondoPrograma> AsignacionesFondoPrograma => Set<AsignacionFondoPrograma>();

    public DbSet<ReservaPresupuestaria> ReservasPresupuestarias => Set<ReservaPresupuestaria>();

    public DbSet<MovimientoPresupuestario> MovimientosPresupuestarios => Set<MovimientoPresupuestario>();

    public DbSet<CalendarioAcademicoPrograma> CalendariosAcademicosPrograma => Set<CalendarioAcademicoPrograma>();

    public DbSet<PlanDesembolsoPrograma> PlanesDesembolsoPrograma => Set<PlanDesembolsoPrograma>();

    public DbSet<CuotaPlanDesembolso> CuotasPlanDesembolso => Set<CuotaPlanDesembolso>();

    public DbSet<Convocatoria> Convocatorias => Set<Convocatoria>();

    public DbSet<DocumentoRequerido> DocumentosRequeridos => Set<DocumentoRequerido>();

    public DbSet<RegistroIdempotencia> RegistrosIdempotencia => Set<RegistroIdempotencia>();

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
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException pg
            && pg.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            if (string.Equals(pg.ConstraintName, "ux_donante_identificacion_fiscal", StringComparison.OrdinalIgnoreCase))
            {
                throw new IdentificacionFiscalDuplicadaException(pg.Detail ?? "duplicada");
            }

            if (string.Equals(pg.ConstraintName, "ux_aporte_donante_referencia_bancaria", StringComparison.OrdinalIgnoreCase))
            {
                throw new ReferenciaBancariaDuplicadaException(pg.Detail ?? "duplicada");
            }

            if (string.Equals(pg.ConstraintName, "ux_universidad_aliada_codigo_institucional", StringComparison.OrdinalIgnoreCase))
            {
                throw new CodigoInstitucionalDuplicadoException(pg.Detail ?? "duplicado");
            }

            if (string.Equals(pg.ConstraintName, "ux_carrera_elegible_universidad_codigo", StringComparison.OrdinalIgnoreCase))
            {
                throw new CodigoCarreraDuplicadoException(Guid.Empty, pg.Detail ?? "duplicado");
            }

            if (string.Equals(pg.ConstraintName, "ux_programa_beca_codigo", StringComparison.OrdinalIgnoreCase))
            {
                throw new CodigoProgramaDuplicadoException(pg.Detail ?? "duplicado");
            }

            if (string.Equals(pg.ConstraintName, "ux_reserva_presupuestaria_programa_referencia", StringComparison.OrdinalIgnoreCase))
            {
                throw new ReservaConParametrosDistintosException(Guid.Empty, Guid.Empty);
            }

            if (string.Equals(pg.ConstraintName, "ux_convocatoria_codigo", StringComparison.OrdinalIgnoreCase))
            {
                throw new CodigoConvocatoriaDuplicadoException(pg.Detail ?? "duplicado");
            }

            if (string.Equals(pg.ConstraintName, "ux_documentos_requeridos_convocatoria_nombre", StringComparison.OrdinalIgnoreCase))
            {
                throw new DocumentoRequeridoDuplicadoException(Guid.Empty, pg.Detail ?? "duplicado");
            }

            throw;
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        base.OnModelCreating(modelBuilder);

        modelBuilder.HasDefaultSchema(Esquema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ProgramasDbContext).Assembly);

        modelBuilder.AddInboxStateEntity(entidad => entidad.ToTable("inbox_state"));
        modelBuilder.AddOutboxStateEntity(entidad => entidad.ToTable("outbox_state"));
        modelBuilder.AddOutboxMessageEntity(entidad => entidad.ToTable("outbox_message"));
    }
}
