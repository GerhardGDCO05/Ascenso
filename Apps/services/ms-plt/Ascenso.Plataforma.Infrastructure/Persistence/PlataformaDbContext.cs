using Ascenso.Plataforma.Domain.Calendario.Agregados;
using Ascenso.Plataforma.Domain.Comunicaciones.Agregados;
using Ascenso.Plataforma.Domain.Comunicaciones.Entidades;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Identidad.Agregados;
using Ascenso.Plataforma.Domain.Identidad.Entidades;
using Ascenso.Plataforma.Domain.Interfaces;
using Ascenso.Plataforma.Domain.Mensajeria.Agregados;
using Ascenso.Plataforma.Domain.Mensajeria.Entidades;
using Ascenso.Plataforma.Domain.Rbac.Agregados;
using Ascenso.Plataforma.Domain.Rbac.Entidades;
using Ascenso.Plataforma.Domain.SeguridadOtp.Agregados;
using MassTransit;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Plataforma.Infrastructure.Persistence;

/// <summary>
/// Contexto de persistencia del microservicio de plataforma, identidad y comunicaciones (<c>MS-PLT</c>).
/// </summary>
public sealed class PlataformaDbContext : DbContext, IUnitOfWork
{
    public const string Esquema = "plataforma";

    public PlataformaDbContext(DbContextOptions<PlataformaDbContext> options)
        : base(options)
    {
    }

    public DbSet<Permiso> Permisos => Set<Permiso>();

    public DbSet<Rol> Roles => Set<Rol>();

    public DbSet<RolPermiso> RolesPermisos => Set<RolPermiso>();

    public DbSet<Persona> Personas => Set<Persona>();

    public DbSet<Usuario> Usuarios => Set<Usuario>();

    public DbSet<AsignacionRol> AsignacionesRoles => Set<AsignacionRol>();

    public DbSet<Notificacion> Notificaciones => Set<Notificacion>();

    public DbSet<ConfiguracionRecordatorio> ConfiguracionesRecordatorio => Set<ConfiguracionRecordatorio>();

    public DbSet<PlazoVigilado> PlazosVigilados => Set<PlazoVigilado>();

    public DbSet<RegistroRecordatorio> RegistrosRecordatorio => Set<RegistroRecordatorio>();

    public DbSet<EventoIntegracionProcesado> EventosIntegracionProcesados => Set<EventoIntegracionProcesado>();

    public DbSet<ExpedienteDestinatario> ExpedientesDestinatario => Set<ExpedienteDestinatario>();

    public DbSet<Consulta> Consultas => Set<Consulta>();

    public DbSet<MensajeConsulta> MensajesConsulta => Set<MensajeConsulta>();

    public DbSet<PeriodoAcademico> PeriodosAcademicos => Set<PeriodoAcademico>();

    public DbSet<AutorizacionOTP> AutorizacionesOtp => Set<AutorizacionOTP>();

    public async Task<int> GuardarCambiosAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return await SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ExcepcionConflictoConcurrencia();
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
        try
        {
            await operacion(cancellationToken);
            await transaccion.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaccion.RollbackAsync(CancellationToken.None);
            ChangeTracker.Clear();
            throw;
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        base.OnModelCreating(modelBuilder);

        modelBuilder.HasDefaultSchema(Esquema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PlataformaDbContext).Assembly);

        modelBuilder.AddInboxStateEntity(e => e.ToTable("inbox_state", Esquema));
        modelBuilder.AddOutboxMessageEntity(e => e.ToTable("outbox_message", Esquema));
        modelBuilder.AddOutboxStateEntity(e => e.ToTable("outbox_state", Esquema));
    }
}
