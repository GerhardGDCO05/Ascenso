using Ascenso.Programas.Domain.Convocatorias.Agregados;
using Ascenso.Programas.Domain.Convocatorias.ObjetosValor;
using Ascenso.Programas.Domain.Enums;
using Ascenso.Programas.Domain.Excepciones;
using Ascenso.Programas.Domain.Programas.Agregados;
using Ascenso.Programas.Domain.Programas.ObjetosValor;
using Ascenso.Programas.Infrastructure.Persistence;
using Ascenso.Programas.Infrastructure.Persistence.Repositorios;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Testcontainers.PostgreSql;

namespace Ascenso.Programas.IntegrationTests.Persistencia;

public sealed class DocumentoRequeridoPostgreSqlTests : IAsyncLifetime
{
    private static readonly DateTimeOffset _fechaBase = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:16-alpine").Build();

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        await using var contexto = CrearContexto();
        await contexto.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
        => await _postgres.DisposeAsync();

    [Fact]
    public async Task ConvocatoriaRepository_AlEditarDocumentoRequerido_PersisteCambiosEnPostgreSql()
    {
        var usuarioId = Guid.CreateVersion7();
        var programa = CrearPrograma(usuarioId);
        var convocatoria = CrearConvocatoria(programa.Id, "HU31-EDIT", usuarioId);
        var documento = convocatoria.AgregarDocumento(
            "IDENTIDAD",
            "Cédula",
            "Original",
            obligatorio: true,
            ["application/pdf"],
            5,
            usuarioId,
            _fechaBase);

        await using (var contexto = CrearContexto())
        {
            await contexto.ProgramasBeca.AddAsync(programa);
            await new ConvocatoriaRepository(contexto).AgregarAsync(convocatoria);
            await contexto.GuardarCambiosAsync();
        }

        await using (var contexto = CrearContexto())
        {
            var repo = new ConvocatoriaRepository(contexto);
            var cargada = (await repo.ObtenerPorIdAsync(convocatoria.Id))!;

            cargada.EditarDocumento(
                documento.Id,
                "IDENTIDAD_VIGENTE",
                "Cédula Actualizada",
                "Anverso y reverso",
                obligatorio: false,
                ["image/jpeg", "application/pdf"],
                3,
                usuarioId,
                _fechaBase.AddHours(1));

            repo.Actualizar(cargada);
            await contexto.GuardarCambiosAsync();
        }

        await using (var contexto = CrearContexto())
        {
            var verificada = await new ConvocatoriaRepository(contexto).ObtenerPorIdAsync(convocatoria.Id);
            verificada.Should().NotBeNull();
            var doc = verificada!.DocumentosRequeridos.Should().ContainSingle().Subject;
            doc.TipoDocumento.Should().Be("IDENTIDAD_VIGENTE");
            doc.Nombre.Should().Be("Cédula Actualizada");
            doc.Descripcion.Should().Be("Anverso y reverso");
            doc.Obligatorio.Should().BeFalse();
            doc.TiposMimePermitidos.Should().Equal("image/jpeg", "application/pdf");
            doc.TamanioMaximoMb.Should().Be(3);
        }
    }

    [Fact]
    public async Task GuardarCambiosAsync_ConNombreDuplicadoEnMismaConvocatoria_LanzaDocumentoRequeridoDuplicadoException()
    {
        var usuarioId = Guid.CreateVersion7();
        var programa = CrearPrograma(usuarioId);
        var convocatoria = CrearConvocatoria(programa.Id, "HU31-UNIQ", usuarioId);
        convocatoria.AgregarDocumento(
            "IDENTIDAD",
            "Cédula",
            null,
            obligatorio: true,
            ["application/pdf"],
            5,
            usuarioId,
            _fechaBase);

        await using (var contexto = CrearContexto())
        {
            await contexto.ProgramasBeca.AddAsync(programa);
            await new ConvocatoriaRepository(contexto).AgregarAsync(convocatoria);
            await contexto.GuardarCambiosAsync();
        }

        await using (var contexto = CrearContexto())
        {
            var convocatoriaSinHijos = await contexto.Convocatorias
                .SingleAsync(c => c.Id == convocatoria.Id);

            convocatoriaSinHijos.AgregarDocumento(
                "OTRO_TIPO",
                "Cédula",
                null,
                obligatorio: false,
                ["application/pdf"],
                2,
                usuarioId,
                _fechaBase.AddMinutes(1));

            var accion = () => contexto.GuardarCambiosAsync();

            await accion.Should()
                .ThrowAsync<DocumentoRequeridoDuplicadoException>()
                .Where(ex => ex.Codigo == DocumentoRequeridoDuplicadoException.CodigoError && ex.EstadoHttp == 409);
        }
    }

    [Fact]
    public async Task InsertarDirectoEnPostgreSql_ConNombreDuplicado_ViolaIndiceUnicoCompuesto()
    {
        var usuarioId = Guid.CreateVersion7();
        var programa = CrearPrograma(usuarioId);
        var convocatoria = CrearConvocatoria(programa.Id, "HU31-IDX", usuarioId);
        convocatoria.AgregarDocumento(
            "IDENTIDAD",
            "Cédula",
            null,
            obligatorio: true,
            ["application/pdf"],
            5,
            usuarioId,
            _fechaBase);

        await using (var contexto = CrearContexto())
        {
            await contexto.ProgramasBeca.AddAsync(programa);
            await new ConvocatoriaRepository(contexto).AgregarAsync(convocatoria);
            await contexto.GuardarCambiosAsync();
        }

        await using var contextoDuplicado = CrearContexto();
        var accion = () => contextoDuplicado.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO programas.documentos_requeridos
                (id, convocatoria_id, tipo_documento, nombre, descripcion, obligatorio, tipos_mime_permitidos, tamanio_maximo_mb, fecha_creacion, usuario_creacion_id, fecha_ultima_modificacion, usuario_modificacion_id, version)
            VALUES
                ({Guid.CreateVersion7()}, {convocatoria.Id}, 'OTRO', 'Cédula', NULL, true, '["application/pdf"]'::jsonb, 2, {_fechaBase}, {usuarioId}, {_fechaBase}, {usuarioId}, 1)
            """);

        await accion.Should()
            .ThrowAsync<PostgresException>()
            .Where(ex => ex.SqlState == PostgresErrorCodes.UniqueViolation
                && ex.ConstraintName == "ux_documentos_requeridos_convocatoria_nombre");
    }

    [Fact]
    public async Task InsertarDirectoEnPostgreSql_ConTamanioMayorA5Mb_ViolaCheckConstraint()
    {
        var usuarioId = Guid.CreateVersion7();
        var programa = CrearPrograma(usuarioId);
        var convocatoria = CrearConvocatoria(programa.Id, "HU31-CHK", usuarioId);

        await using (var contexto = CrearContexto())
        {
            await contexto.ProgramasBeca.AddAsync(programa);
            await new ConvocatoriaRepository(contexto).AgregarAsync(convocatoria);
            await contexto.GuardarCambiosAsync();
        }

        await using var contextoInvalido = CrearContexto();
        var accion = () => contextoInvalido.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO programas.documentos_requeridos
                (id, convocatoria_id, tipo_documento, nombre, descripcion, obligatorio, tipos_mime_permitidos, tamanio_maximo_mb, fecha_creacion, usuario_creacion_id, fecha_ultima_modificacion, usuario_modificacion_id, version)
            VALUES
                ({Guid.CreateVersion7()}, {convocatoria.Id}, 'NOTAS', 'Notas', NULL, true, '["application/pdf"]'::jsonb, 6, {_fechaBase}, {usuarioId}, {_fechaBase}, {usuarioId}, 1)
            """);

        await accion.Should()
            .ThrowAsync<PostgresException>()
            .Where(ex => ex.SqlState == PostgresErrorCodes.CheckViolation
                && ex.ConstraintName == "ck_documento_requerido_tamanio_positivo");
    }

    private ProgramasDbContext CrearContexto()
    {
        var opciones = new DbContextOptionsBuilder<ProgramasDbContext>()
            .UseNpgsql(
                _postgres.GetConnectionString(),
                npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", ProgramasDbContext.Esquema))
            .Options;

        return new ProgramasDbContext(opciones);
    }

    private static ProgramaBeca CrearPrograma(Guid usuarioId)
        => ProgramaBeca.Crear(
            $"PRG-{Guid.NewGuid():N}"[..12],
            "Programa HU 3.1",
            "Descripción",
            new PoliticaCobertura(ModalidadCobertura.Total, 100.00m, 0.00m, "USD"),
            10,
            5,
            "2026-1",
            new DateOnly(2026, 1, 1),
            new DateOnly(2026, 12, 31),
            false,
            true,
            null,
            usuarioId);

    private static Convocatoria CrearConvocatoria(Guid programaId, string codigo, Guid usuarioId)
        => Convocatoria.CrearBorrador(
            programaId,
            "2026-I",
            codigo,
            "Convocatoria HU 3.1",
            new DateTimeOffset(2026, 12, 10, 4, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 12, 20, 3, 59, 59, TimeSpan.Zero),
            new DateTimeOffset(2026, 12, 22, 3, 59, 59, TimeSpan.Zero),
            new DateTimeOffset(2026, 12, 22, 4, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 12, 30, 3, 59, 59, TimeSpan.Zero),
            true,
            3,
            new CriteriosElegibilidadCiclo(15.00m, 17, 25, 1200.00m, [Guid.NewGuid()], [Guid.NewGuid()]),
            usuarioId,
            _fechaBase);
}
