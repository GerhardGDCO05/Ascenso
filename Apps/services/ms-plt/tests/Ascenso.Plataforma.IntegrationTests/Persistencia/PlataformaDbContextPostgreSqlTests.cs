using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Infrastructure.Persistence;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Ascenso.Plataforma.IntegrationTests.Persistencia;

[Collection(ColeccionPostgreSql.Nombre)]
public sealed class PlataformaDbContextPostgreSqlTests
{
    private readonly PostgreSqlFixture _fixture;

    public PlataformaDbContextPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task PlataformaDbContext_ConPostgresReal_UsaEsquemaPlataformaYRespondeConexion()
    {
        // Arrange
        await using var contexto = _fixture.CrearContexto();

        // Act
        var conectado = await contexto.Database.CanConnectAsync();
        var esquemaPorDefecto = contexto.Model.GetDefaultSchema();

        // Assert
        conectado.Should().BeTrue();
        esquemaPorDefecto.Should().Be("plataforma");
    }

    [Fact]
    public async Task EjecutarEnTransaccionAsync_ConOperacionValidaYGuardarCambios_ConfirmaSinErrores()
    {
        // Arrange
        await using var contexto = _fixture.CrearContexto();

        // Act
        await contexto.EjecutarEnTransaccionAsync(async ct =>
        {
            await contexto.Database.ExecuteSqlRawAsync(
                "CREATE SCHEMA IF NOT EXISTS plataforma;",
                ct);
            await contexto.GuardarCambiosAsync(ct);
        });

        // Assert
        var existeEsquema = await contexto.Database
            .SqlQuery<int>(
                $"SELECT 1 AS \"Value\" FROM information_schema.schemata WHERE schema_name = 'plataforma'")
            .SingleOrDefaultAsync();

        existeEsquema.Should().Be(1);
    }

    [Fact]
    public void TraducirSiAplica_CuandoPostgresReportaUniqueViolation23505_TraduceAConflictoUnicidad409()
    {
        // Arrange
        var pgExcepcion = new PostgresException(
            "duplicate key value violates unique constraint",
            "ERROR",
            "ERROR",
            PostgresErrorCodes.UniqueViolation,
            constraintName: "ux_plataforma_ejemplo");
        var dbUpdate = new DbUpdateException("Error único", pgExcepcion);

        // Act
        var traducida = TraductorExcepcionesPersistencia.TraducirSiAplica(dbUpdate);

        // Assert
        var conflicto = traducida.Should().BeOfType<ExcepcionConflictoConcurrencia>().Subject;
        conflicto.EstadoHttp.Should().Be(409);
        conflicto.Codigo.Should().Be(ExcepcionConflictoConcurrencia.CodigoRestriccionUnicidad);
    }
}
