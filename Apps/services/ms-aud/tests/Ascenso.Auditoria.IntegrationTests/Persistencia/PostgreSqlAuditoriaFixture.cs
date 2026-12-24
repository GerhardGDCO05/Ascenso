using Ascenso.Auditoria.Infrastructure.Adapters.Persistence;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

namespace Ascenso.Auditoria.IntegrationTests.Persistencia;

/// <summary>
/// Levanta un PostgreSQL real en Docker y aplica las migraciones de MS-AUD.
/// </summary>
public sealed class PostgreSqlAuditoriaFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public string CadenaConexion => _postgres.GetConnectionString();

    public AuditoriaDbContext CrearDbContext()
        => new(AuditoriaDbContextFactory.CrearOpciones(CadenaConexion));

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();

        await using var dbContext = CrearDbContext();
        await dbContext.Database.MigrateAsync();
    }

    public Task DisposeAsync()
        => _postgres.DisposeAsync().AsTask();
}
