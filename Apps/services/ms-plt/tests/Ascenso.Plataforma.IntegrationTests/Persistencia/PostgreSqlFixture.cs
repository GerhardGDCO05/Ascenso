using Ascenso.Plataforma.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

namespace Ascenso.Plataforma.IntegrationTests.Persistencia;

/// <summary>
/// Contenedor PostgreSQL compartido por las pruebas de persistencia de MS-PLT.
/// </summary>
public sealed class PostgreSqlFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _contenedor = new PostgreSqlBuilder("postgres:17")
        .WithDatabase("ascenso_plataforma")
        .WithUsername("postgres")
        .WithPassword("postgres")
        .Build();

    public string CadenaConexion => _contenedor.GetConnectionString();

    public async Task InitializeAsync()
    {
        await _contenedor.StartAsync();

        await using var contexto = CrearContexto();
        await contexto.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
        => await _contenedor.DisposeAsync();

    public PlataformaDbContext CrearContexto()
    {
        var opciones = new DbContextOptionsBuilder<PlataformaDbContext>()
            .UseNpgsql(
                CadenaConexion,
                npgsql => npgsql.MigrationsHistoryTable(
                    "__ef_migrations_history",
                    PlataformaDbContext.Esquema))
            .Options;

        return new PlataformaDbContext(opciones);
    }
}

[CollectionDefinition(Nombre)]
public sealed class ColeccionPostgreSql : ICollectionFixture<PostgreSqlFixture>
{
    public const string Nombre = "PostgreSQL";
}
