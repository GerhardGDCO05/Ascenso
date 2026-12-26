using Ascenso.Postulaciones.Domain.Borradores.Agregados;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Postulantes.Agregados;
using Ascenso.Postulaciones.Domain.Postulantes.ObjetosValor;
using Ascenso.Postulaciones.Infrastructure.Persistence;
using Ascenso.Postulaciones.Infrastructure.Persistence.Repositorios;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Ascenso.Postulaciones.IntegrationTests.Persistencia;

[Collection(ColeccionPostgreSql.Nombre)]
public sealed class DocumentoSoporteBorradorPostgreSqlTests
{
    private static readonly DateTimeOffset _ahora = new(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);
    private readonly PostgreSqlFixture _fixture;

    public DocumentoSoporteBorradorPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task BorradorRepository_AlCargarReemplazarYEliminarDocumento_PersisteCorrectamenteEnPostgreSql()
    {
        var usuarioId = Guid.CreateVersion7();
        var postulante = CrearPostulante(usuarioId);
        var borrador = BorradorPostulacion.Crear(
            postulante.Id,
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            usuarioId,
            _ahora);
        var requisitoId = Guid.CreateVersion7();

        await using (var contexto = _fixture.CrearContexto())
        {
            await new PostulanteRepository(contexto).AgregarAsync(postulante);
            await new BorradorPostulacionRepository(contexto).AgregarAsync(borrador);
            await contexto.GuardarCambiosAsync();
        }

        await using (var contexto = _fixture.CrearContexto())
        {
            var repo = new BorradorPostulacionRepository(contexto);
            var cargado = (await repo.ObtenerParaActualizarPorIdAsync(borrador.Id))!;

            cargado.RegistrarOReemplazarDocumento(
                requisitoId,
                "notas_v1.pdf",
                "application/pdf",
                1024,
                "borradores/1/v1.pdf",
                new string('a', 64),
                usuarioId,
                _ahora.AddMinutes(1));

            await contexto.GuardarCambiosAsync();
        }

        await using (var contexto = _fixture.CrearContexto())
        {
            var repo = new BorradorPostulacionRepository(contexto);
            var cargado = (await repo.ObtenerParaActualizarPorIdAsync(borrador.Id))!;

            var (_, rutaAnterior) = cargado.RegistrarOReemplazarDocumento(
                requisitoId,
                "notas_v2.pdf",
                "application/pdf",
                2048,
                "borradores/1/v2.pdf",
                new string('b', 64),
                usuarioId,
                _ahora.AddMinutes(2));

            rutaAnterior.Should().Be("borradores/1/v1.pdf");
            await contexto.GuardarCambiosAsync();
        }

        await using (var contexto = _fixture.CrearContexto())
        {
            var lectura = await new BorradorPostulacionRepository(contexto).ObtenerPorIdAsync(borrador.Id);
            lectura.Should().NotBeNull();
            var doc = lectura!.Documentos.Should().ContainSingle().Subject;
            doc.NombreArchivoOriginal.Should().Be("notas_v2.pdf");
            doc.TamanioBytes.Should().Be(2048);
        }

        await using (var contexto = _fixture.CrearContexto())
        {
            var repo = new BorradorPostulacionRepository(contexto);
            var cargado = (await repo.ObtenerParaActualizarPorIdAsync(borrador.Id))!;
            cargado.EliminarDocumento(requisitoId, usuarioId, _ahora.AddMinutes(3));
            await contexto.GuardarCambiosAsync();
        }

        await using (var contexto = _fixture.CrearContexto())
        {
            var lectura = await new BorradorPostulacionRepository(contexto).ObtenerPorIdAsync(borrador.Id);
            lectura!.Documentos.Should().BeEmpty();
        }
    }

    [Fact]
    public async Task InsertarDirectoEnPostgreSql_DocumentoDuplicadoMismoRequisito_ViolaIndiceUnico()
    {
        var usuarioId = Guid.CreateVersion7();
        var postulante = CrearPostulante(usuarioId);
        var borrador = BorradorPostulacion.Crear(
            postulante.Id,
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            usuarioId,
            _ahora);
        var requisitoId = Guid.CreateVersion7();

        borrador.RegistrarOReemplazarDocumento(
            requisitoId, "notas.pdf", "application/pdf", 1024, "r1.pdf", new string('a', 64), usuarioId, _ahora);

        await using (var contexto = _fixture.CrearContexto())
        {
            await new PostulanteRepository(contexto).AgregarAsync(postulante);
            await new BorradorPostulacionRepository(contexto).AgregarAsync(borrador);
            await contexto.GuardarCambiosAsync();
        }

        await using var contextoDup = _fixture.CrearContexto();
        var accion = () => contextoDup.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO postulaciones.documentos_soporte_borrador
                (id, borrador_postulacion_id, documento_requerido_id, nombre_archivo_original, tipo_mime, tamanio_bytes, ruta_almacenamiento, hash_sha256, fecha_carga, fecha_creacion, usuario_creacion_id, fecha_ultima_modificacion, usuario_modificacion_id, version)
            VALUES
                ({Guid.CreateVersion7()}, {borrador.Id}, {requisitoId}, 'dup.pdf', 'application/pdf', 1024, 'r2.pdf', {new string('b', 64)}, {_ahora}, {_ahora}, {usuarioId}, {_ahora}, {usuarioId}, 1)
            """);

        await accion.Should()
            .ThrowAsync<PostgresException>()
            .Where(ex => ex.SqlState == PostgresErrorCodes.UniqueViolation
                && ex.ConstraintName == TraductorExcepcionesPersistencia.IndiceDocumentoSoporteBorradorUnico);
    }

    [Fact]
    public async Task InsertarDirectoEnPostgreSql_ConTamanioMayorA5Mb_ViolaCheckConstraint()
    {
        var usuarioId = Guid.CreateVersion7();
        var postulante = CrearPostulante(usuarioId);
        var borrador = BorradorPostulacion.Crear(
            postulante.Id,
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            usuarioId,
            _ahora);

        await using (var contexto = _fixture.CrearContexto())
        {
            await new PostulanteRepository(contexto).AgregarAsync(postulante);
            await new BorradorPostulacionRepository(contexto).AgregarAsync(borrador);
            await contexto.GuardarCambiosAsync();
        }

        await using var contextoCheck = _fixture.CrearContexto();
        var accion = () => contextoCheck.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO postulaciones.documentos_soporte_borrador
                (id, borrador_postulacion_id, documento_requerido_id, nombre_archivo_original, tipo_mime, tamanio_bytes, ruta_almacenamiento, hash_sha256, fecha_carga, fecha_creacion, usuario_creacion_id, fecha_ultima_modificacion, usuario_modificacion_id, version)
            VALUES
                ({Guid.CreateVersion7()}, {borrador.Id}, {Guid.CreateVersion7()}, 'grande.pdf', 'application/pdf', {5L * 1024L * 1024L + 1L}, 'r.pdf', {new string('c', 64)}, {_ahora}, {_ahora}, {usuarioId}, {_ahora}, {usuarioId}, 1)
            """);

        await accion.Should()
            .ThrowAsync<PostgresException>()
            .Where(ex => ex.SqlState == PostgresErrorCodes.CheckViolation
                && ex.ConstraintName == "ck_documentos_soporte_borrador_tamanio_valido");
    }

    private static Postulante CrearPostulante(Guid usuarioId)
        => Postulante.Crear(
            null,
            usuarioId,
            $"V-{(uint)usuarioId.GetHashCode() % 900_000_000u + 100_000_000u}",
            "Elena",
            "Rojas",
            new DatosContacto($"elena.{Guid.NewGuid():N}@example.com", "+59170000010"),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            CondicionAcademicaIngreso.Admitido,
            true,
            _ahora.AddDays(-2));
}
