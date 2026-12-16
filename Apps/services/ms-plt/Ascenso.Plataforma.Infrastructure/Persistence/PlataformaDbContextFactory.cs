using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Ascenso.Plataforma.Infrastructure.Persistence;

/// <summary>
/// Fábrica en tiempo de diseño para herramientas y migraciones de EF Core.
/// </summary>
public sealed class PlataformaDbContextFactory : IDesignTimeDbContextFactory<PlataformaDbContext>
{
    public const string CadenaConexionPorDefecto =
        "Host=localhost;Port=5432;Database=ascenso_plataforma;Username=postgres;Password=postgres";

    public PlataformaDbContext CreateDbContext(string[] args)
    {
        var cadenaConexion = Environment.GetEnvironmentVariable("ConnectionStrings__Plataforma");
        if (string.IsNullOrWhiteSpace(cadenaConexion))
        {
            cadenaConexion = CadenaConexionPorDefecto;
        }

        var opciones = new DbContextOptionsBuilder<PlataformaDbContext>()
            .UseNpgsql(
                cadenaConexion,
                npgsql => npgsql.MigrationsHistoryTable(
                    "__ef_migrations_history",
                    PlataformaDbContext.Esquema))
            .Options;

        return new PlataformaDbContext(opciones);
    }
}
