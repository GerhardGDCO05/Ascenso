using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Ascenso.Auditoria.Infrastructure.Adapters.Persistence;

/// <summary>
/// Fábrica en tiempo de diseño para las herramientas y migraciones de EF Core.
/// </summary>
public sealed class AuditoriaDbContextFactory : IDesignTimeDbContextFactory<AuditoriaDbContext>
{
    public const string CadenaConexionPorDefecto =
        "Host=localhost;Port=5432;Database=ascenso_auditoria;Username=postgres;Password=postgres";

    public AuditoriaDbContext CreateDbContext(string[] args)
    {
        var cadenaConexion = Environment.GetEnvironmentVariable("ConnectionStrings__Auditoria");
        if (string.IsNullOrWhiteSpace(cadenaConexion))
        {
            cadenaConexion = CadenaConexionPorDefecto;
        }

        return new AuditoriaDbContext(CrearOpciones(cadenaConexion));
    }

    public static DbContextOptions<AuditoriaDbContext> CrearOpciones(string cadenaConexion)
        => new DbContextOptionsBuilder<AuditoriaDbContext>()
            .UseNpgsql(
                cadenaConexion,
                npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", AuditoriaDbContext.Esquema))
            .Options;
}
