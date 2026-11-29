using Ascenso.Postulaciones.Infrastructure.Persistence;
using Ascenso.Postulaciones.Infrastructure.Persistence.Migrations;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace Ascenso.Postulaciones.IntegrationTests.Persistencia;

[Collection(ColeccionPostgreSql.Nombre)]
public sealed class MigracionConflictosInteresTests
{
    private readonly PostgreSqlFixture _fixture;

    public MigracionConflictosInteresTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Debe_AplicarYRevertirLaMigracionConflictosInteresEnPostgreSqlReal_Cuando_SeEjecutaUpYDown()
    {
        var nombreBaseDatosTemporal = $"mig_conflictos_{Guid.NewGuid():N}";
        var builderConexion = new NpgsqlConnectionStringBuilder(_fixture.CadenaConexion);

        await using (var conexionAdmin = new NpgsqlConnection(builderConexion.ConnectionString))
        {
            await conexionAdmin.OpenAsync();
            await using var cmdCrear = conexionAdmin.CreateCommand();
            cmdCrear.CommandText = $"CREATE DATABASE \"{nombreBaseDatosTemporal}\"";
            await cmdCrear.ExecuteNonQueryAsync();
        }

        try
        {
            var builderTemporal = new NpgsqlConnectionStringBuilder(_fixture.CadenaConexion)
            {
                Database = nombreBaseDatosTemporal
            };

            var opciones = new DbContextOptionsBuilder<PostulacionesDbContext>()
                .UseNpgsql(
                    builderTemporal.ConnectionString,
                    npgsql => npgsql.MigrationsHistoryTable(
                        "__ef_migrations_history",
                        PostulacionesDbContext.Esquema))
                .Options;

            await using var contexto = new PostulacionesDbContext(opciones);
            var migrador = contexto.GetService<IMigrator>();

            // Migrar primero hasta la migración previa y luego aplicar ConflictosInteres (Up)
            await migrador.MigrateAsync(nameof(ListaEsperaPostulaciones));
            await migrador.MigrateAsync(nameof(ConflictosInteres));

            await using var conexion = new NpgsqlConnection(builderTemporal.ConnectionString);
            await conexion.OpenAsync();

            var tablaExiste = await TablaExisteAsync(conexion, "postulaciones", "conflictos_interes");
            tablaExiste.Should().BeTrue();

            var columnas = await ObtenerColumnasAsync(conexion, "postulaciones", "conflictos_interes");
            columnas.Should().Contain([
                "id",
                "postulacion_id",
                "convocatoria_id",
                "usuario_declarante_id",
                "rol_declarante",
                "motivo_justificado",
                "fecha_declaracion",
                "ip_origen",
                "irreversible",
                "estado_seguimiento",
                "asignacion_reasignada_id",
                "asignacion_reemplazo_id",
                "usuario_reemplazo_delegado_id",
                "tipo_delegado",
                "fecha_delegacion",
                "delegado_por_usuario_id",
                "fecha_creacion",
                "usuario_creacion_id",
                "fecha_ultima_modificacion",
                "usuario_modificacion_id",
                "version"
            ]);

            var indices = await ObtenerIndicesAsync(conexion, "postulaciones", "conflictos_interes");
            indices.Should().Contain([
                TraductorExcepcionesPersistencia.IndiceConflictoInteresDeclarantePostulacionUnico,
                "ix_conflictos_interes_postulacion",
                "ix_conflictos_interes_convocatoria_estado"
            ]);

            var restriccionesCheck = await ObtenerRestriccionesAsync(conexion, "postulaciones", "conflictos_interes", 'c');
            restriccionesCheck.Should().Contain([
                "ck_conflictos_interes_irreversible",
                "ck_conflictos_interes_rol",
                "ck_conflictos_interes_estado",
                "ck_conflictos_interes_motivo",
                "ck_conflictos_interes_tipo_delegado",
                "ck_conflictos_interes_coherencia"
            ]);

            var clavesForaneas = await ObtenerRestriccionesAsync(conexion, "postulaciones", "conflictos_interes", 'f');
            clavesForaneas.Should().Contain([
                "fk_conflictos_interes_asignacion_reasignada",
                "fk_conflictos_interes_asignacion_reemplazo"
            ]);

            // Revertir la migración (Down) hacia ListaEsperaPostulaciones
            await migrador.MigrateAsync(nameof(ListaEsperaPostulaciones));

            var tablaExisteDespuesDeDown = await TablaExisteAsync(conexion, "postulaciones", "conflictos_interes");
            tablaExisteDespuesDeDown.Should().BeFalse();
        }
        finally
        {
            NpgsqlConnection.ClearAllPools();
            await using var conexionAdmin = new NpgsqlConnection(builderConexion.ConnectionString);
            await conexionAdmin.OpenAsync();
            await using var cmdEliminar = conexionAdmin.CreateCommand();
            cmdEliminar.CommandText = $"DROP DATABASE IF EXISTS \"{nombreBaseDatosTemporal}\" WITH (FORCE)";
            await cmdEliminar.ExecuteNonQueryAsync();
        }
    }

    private static async Task<bool> TablaExisteAsync(
        NpgsqlConnection conexion,
        string esquema,
        string tabla)
    {
        await using var cmd = conexion.CreateCommand();
        cmd.CommandText = """
            SELECT EXISTS (
                SELECT 1
                FROM information_schema.tables
                WHERE table_schema = @esquema
                  AND table_name = @tabla
            );
            """;
        cmd.Parameters.AddWithValue("esquema", esquema);
        cmd.Parameters.AddWithValue("tabla", tabla);
        return (bool)(await cmd.ExecuteScalarAsync())!;
    }

    private static async Task<List<string>> ObtenerColumnasAsync(
        NpgsqlConnection conexion,
        string esquema,
        string tabla)
    {
        var resultado = new List<string>();
        await using var cmd = conexion.CreateCommand();
        cmd.CommandText = """
            SELECT column_name
            FROM information_schema.columns
            WHERE table_schema = @esquema
              AND table_name = @tabla;
            """;
        cmd.Parameters.AddWithValue("esquema", esquema);
        cmd.Parameters.AddWithValue("tabla", tabla);
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            resultado.Add(reader.GetString(0));
        }

        return resultado;
    }

    private static async Task<List<string>> ObtenerIndicesAsync(
        NpgsqlConnection conexion,
        string esquema,
        string tabla)
    {
        var resultado = new List<string>();
        await using var cmd = conexion.CreateCommand();
        cmd.CommandText = """
            SELECT indexname
            FROM pg_indexes
            WHERE schemaname = @esquema
              AND tablename = @tabla;
            """;
        cmd.Parameters.AddWithValue("esquema", esquema);
        cmd.Parameters.AddWithValue("tabla", tabla);
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            resultado.Add(reader.GetString(0));
        }

        return resultado;
    }

    private static async Task<List<string>> ObtenerRestriccionesAsync(
        NpgsqlConnection conexion,
        string esquema,
        string tabla,
        char tipo)
    {
        var resultado = new List<string>();
        await using var cmd = conexion.CreateCommand();
        cmd.CommandText = """
            SELECT c.conname
            FROM pg_constraint c
            JOIN pg_class t ON t.oid = c.conrelid
            JOIN pg_namespace n ON n.oid = t.relnamespace
            WHERE n.nspname = @esquema
              AND t.relname = @tabla
              AND c.contype = @tipo;
            """;
        cmd.Parameters.AddWithValue("esquema", esquema);
        cmd.Parameters.AddWithValue("tabla", tabla);
        cmd.Parameters.AddWithValue("tipo", tipo);
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            resultado.Add(reader.GetString(0));
        }

        return resultado;
    }
}
