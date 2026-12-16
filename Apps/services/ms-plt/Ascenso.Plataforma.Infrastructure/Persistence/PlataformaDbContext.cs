using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Identidad.Agregados;
using Ascenso.Plataforma.Domain.Identidad.Entidades;
using Ascenso.Plataforma.Domain.Interfaces;
using Ascenso.Plataforma.Domain.Rbac.Agregados;
using Ascenso.Plataforma.Domain.Rbac.Entidades;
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
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PlataformaDbContext).Assembly);
    }
}
